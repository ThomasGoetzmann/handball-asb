// Edge Function "notify-selection" : Notification de Sélection déclenchée par l'Entraîneur
// (bouton « Notifier les joueurs », issue #203). Câblage Supabase/web-push réel — logique testée
// dans handler.ts.
//
// Autorisation : has_permission('gerer_selection_match') sur l'Équipe du Match via RPC, avec un
// client scopé au JWT de l'appelant (même schéma que create-user). Les lectures/écritures de
// données passent ensuite par service_role : la table selection_notification n'a aucune policy.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import * as webpush from "npm:web-push@4";
import { createHandler, type NotifySelectionDeps } from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_ANON_KEY = Deno.env.get("SUPABASE_ANON_KEY")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;
const VAPID_PUBLIC_KEY = Deno.env.get("VAPID_PUBLIC_KEY")!;
const VAPID_PRIVATE_KEY = Deno.env.get("VAPID_PRIVATE_KEY")!;
const VAPID_SUBJECT = Deno.env.get("VAPID_SUBJECT")!;

webpush.setVapidDetails(VAPID_SUBJECT, VAPID_PUBLIC_KEY, VAPID_PRIVATE_KEY);

const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);

async function loadMatchTeamId(matchId: string): Promise<string | null> {
  const { data, error } = await adminClient.from("match").select("team_id").eq("id", matchId).maybeSingle();
  if (error) {
    throw new Error(error.message);
  }
  return data?.team_id ?? null;
}

async function loadMemberUserIds(teamId: string, roleName: "player" | "coach"): Promise<string[]> {
  const { data, error } = await adminClient
    .from("membership")
    .select("user_id, role_id!inner(name)")
    .eq("team_id", teamId)
    .eq("role_id.name", roleName)
    .is("end_date", null);
  if (error) {
    throw new Error(error.message);
  }
  return (data ?? []).map((membership) => membership.user_id);
}

const deps: NotifySelectionDeps = {
  async isAuthorizedCaller(jwt, matchId) {
    const scopedClient = createClient(SUPABASE_URL, SUPABASE_ANON_KEY, {
      global: { headers: { Authorization: `Bearer ${jwt}` } },
    });

    const { data: caller } = await scopedClient.auth.getUser(jwt);
    const callerId = caller?.user?.id;
    if (!callerId) {
      return false;
    }

    const teamId = await loadMatchTeamId(matchId);
    if (!teamId) {
      return false;
    }

    const { data: authorized } = await scopedClient.rpc("has_permission", {
      p_user_id: callerId,
      p_permission_name: "gerer_selection_match",
      p_team_id: teamId,
    });
    return authorized === true;
  },

  now() {
    return new Date();
  },

  async loadMatch(matchId) {
    const { data, error } = await adminClient
      .from("match")
      .select("starts_at, cancelled, competition:competition_id(label)")
      .eq("id", matchId)
      .maybeSingle();
    if (error) {
      throw new Error(error.message);
    }
    if (!data) {
      return null;
    }

    return {
      startsAt: data.starts_at ? new Date(data.starts_at as string) : null,
      cancelled: data.cancelled as boolean,
      competitionLabel: (data.competition as unknown as { label: string } | null)?.label ?? "",
    };
  },

  async loadSelection(matchId) {
    const teamId = await loadMatchTeamId(matchId);
    if (!teamId) {
      throw new Error("Match introuvable");
    }

    const [activePlayerUserIds, coachUserIds] = await Promise.all([
      loadMemberUserIds(teamId, "player"),
      loadMemberUserIds(teamId, "coach"),
    ]);

    const { data: responses, error: responseError } = await adminClient
      .from("response")
      .select("id, user_id")
      .eq("match_id", matchId)
      .eq("value", "present");
    if (responseError) {
      throw new Error(responseError.message);
    }
    const presentResponses = (responses ?? []).filter(
      (response) => response.user_id !== null && activePlayerUserIds.includes(response.user_id),
    );

    const { data: selections, error: selectionError } = await adminClient
      .from("match_selection")
      .select("response_id")
      .in("response_id", presentResponses.map((response) => response.id));
    if (selectionError) {
      throw new Error(selectionError.message);
    }
    const selectedResponseIds = new Set((selections ?? []).map((selection) => selection.response_id));

    const { data: notified, error: notifiedError } = await adminClient
      .from("selection_notification")
      .select("user_id")
      .eq("match_id", matchId);
    if (notifiedError) {
      throw new Error(notifiedError.message);
    }

    return {
      selectedUserIds: presentResponses.filter((r) => selectedResponseIds.has(r.id)).map((r) => r.user_id as string),
      presentUserIds: presentResponses.map((r) => r.user_id as string),
      coachUserIds,
      notifiedUserIds: (notified ?? []).map((row) => row.user_id),
    };
  },

  // Insert on conflict do nothing : seules les lignes réellement insérées sont renvoyées, ce qui
  // empêche deux appels simultanés de notifier deux fois le même Joueur.
  async reserveNotified(matchId, userIds) {
    if (userIds.length === 0) {
      return [];
    }

    const { data, error } = await adminClient
      .from("selection_notification")
      .upsert(userIds.map((userId) => ({ match_id: matchId, user_id: userId })), {
        onConflict: "match_id,user_id",
        ignoreDuplicates: true,
      })
      .select("user_id");
    if (error) {
      throw new Error(error.message);
    }
    return (data ?? []).map((row) => row.user_id);
  },

  // Delete returning : seules les lignes réellement supprimées sont renvoyées.
  async releaseNotified(matchId, userIds) {
    if (userIds.length === 0) {
      return [];
    }

    const { data, error } = await adminClient
      .from("selection_notification")
      .delete()
      .eq("match_id", matchId)
      .in("user_id", userIds)
      .select("user_id");
    if (error) {
      throw new Error(error.message);
    }
    return (data ?? []).map((row) => row.user_id);
  },

  async sendPush(userIds, message) {
    const { data: subscriptions, error } = await adminClient
      .from("push_subscriptions")
      .select("endpoint, p256dh, auth")
      .in("user_id", userIds);
    if (error) {
      throw new Error(error.message);
    }

    for (const subscription of subscriptions ?? []) {
      try {
        await webpush.sendNotification(
          { endpoint: subscription.endpoint, keys: { p256dh: subscription.p256dh, auth: subscription.auth } },
          JSON.stringify(message),
        );
      } catch (pushError) {
        // Un abonnement expiré/invalide ne doit pas empêcher l'envoi aux autres destinataires.
        console.error(`Échec d'envoi push (endpoint: ${subscription.endpoint.slice(0, 50)}...): ${pushError}`);
      }
    }
  },
};

Deno.serve(createHandler(deps));
