// Edge Function "send-reminders" : rappel automatique aux non-répondants (issues #102
// Entraînement et #103 Match). Câblage Supabase/web-push réel — logique testée dans handler.ts.
//
// Appelée par pg_cron via pg_net (voir migration 20260902030000_send_reminders_cron.sql), jamais
// directement par l'app : autorisation par secret partagé CRON_SECRET, à poser en secret Supabase
// Edge Functions (comme VAPID_PRIVATE_KEY, issue #101) et dans Vault côté SQL — jamais dans le repo.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import * as webpush from "npm:web-push@4";
import {
  createHandler,
  type MatchDue,
  type PushSubscriptionRecord,
  type SendRemindersDeps,
  type TrainingDue,
} from "./handler.ts";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;
const CRON_SECRET = Deno.env.get("CRON_SECRET")!;
const VAPID_PUBLIC_KEY = Deno.env.get("VAPID_PUBLIC_KEY")!;
const VAPID_PRIVATE_KEY = Deno.env.get("VAPID_PRIVATE_KEY")!;
const VAPID_SUBJECT = Deno.env.get("VAPID_SUBJECT")!;

webpush.setVapidDetails(VAPID_SUBJECT, VAPID_PUBLIC_KEY, VAPID_PRIVATE_KEY);

const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);

// Abonnements push des Adhésions actives Rôle Joueur de l'Équipe sans Réponse (Set des user_id
// ayant déjà répondu, propre au Training ou au Match appelant) — factorisé car identique pour
// les deux (issues #101, #102, #103).
async function findSubscriptionsForPendingPlayers(
  teamId: string,
  respondedUserIds: Set<string>,
): Promise<PushSubscriptionRecord[]> {
  const { data: memberships, error: membershipError } = await adminClient
    .from("membership")
    .select("user_id, role_id!inner(name)")
    .eq("team_id", teamId)
    .eq("role_id.name", "player")
    .is("end_date", null);
  if (membershipError) {
    throw new Error(membershipError.message);
  }

  const pendingUserIds = (memberships ?? [])
    .map((membership) => membership.user_id)
    .filter((userId) => !respondedUserIds.has(userId));
  if (pendingUserIds.length === 0) {
    return [];
  }

  const { data: subscriptions, error: subscriptionError } = await adminClient
    .from("push_subscriptions")
    .select("endpoint, p256dh, auth")
    .in("user_id", pendingUserIds);
  if (subscriptionError) {
    throw new Error(subscriptionError.message);
  }
  return subscriptions ?? [];
}

const deps: SendRemindersDeps = {
  isAuthorizedCaller(authHeader) {
    return authHeader === `Bearer ${CRON_SECRET}`;
  },

  now() {
    return new Date();
  },

  async findTrainingsDueForCheck(now) {
    const { data, error } = await adminClient
      .from("training")
      .select("id, team_id, starts_at, label")
      .eq("cancelled", false)
      .eq("notified", false)
      .gte("starts_at", now.toISOString())
      .order("starts_at", { ascending: true });
    if (error) {
      throw new Error(error.message);
    }

    // Un seul Entraînement par Équipe : le premier (données déjà triées par starts_at).
    const firstPerTeam = new Map<string, TrainingDue>();
    for (const row of data ?? []) {
      if (!firstPerTeam.has(row.team_id)) {
        firstPerTeam.set(row.team_id, { id: row.id, startsAt: new Date(row.starts_at), label: row.label });
      }
    }
    return [...firstPerTeam.values()];
  },

  async findRecipientSubscriptions(trainingId) {
    const { data: training, error: trainingError } = await adminClient
      .from("training")
      .select("team_id")
      .eq("id", trainingId)
      .single();
    if (trainingError || !training) {
      throw new Error(trainingError?.message ?? "Entraînement introuvable");
    }

    const { data: responses, error: responseError } = await adminClient
      .from("response")
      .select("user_id")
      .eq("training_id", trainingId);
    if (responseError) {
      throw new Error(responseError.message);
    }
    const respondedUserIds = new Set((responses ?? []).map((response) => response.user_id));
    return findSubscriptionsForPendingPlayers(training.team_id, respondedUserIds);
  },

  // Tous les Matchs non notifiés dont la date est connue (starts_at non null) — la déduplication
  // par Équipe et la fenêtre 7 jours restent gérées par handler.ts (isMatchWithinReminderWindow),
  // pas ici : chaque Match reçoit sa propre notification (issue #103, multi-Compétitions).
  async findMatchesDueForCheck(now): Promise<MatchDue[]> {
    const { data, error } = await adminClient
      .from("match")
      .select("id, starts_at, opponent, competition:competition_id(label)")
      .eq("cancelled", false)
      .eq("notified", false)
      .not("starts_at", "is", null)
      .gte("starts_at", now.toISOString())
      .order("starts_at", { ascending: true });
    if (error) {
      throw new Error(error.message);
    }

    return (data ?? []).map((row) => ({
      id: row.id,
      startsAt: new Date(row.starts_at as string),
      competitionLabel: (row.competition as unknown as { label: string } | null)?.label ?? "",
      opponent: row.opponent as string | null,
    }));
  },

  async findRecipientSubscriptionsForMatch(matchId) {
    const { data: match, error: matchError } = await adminClient
      .from("match")
      .select("team_id")
      .eq("id", matchId)
      .single();
    if (matchError || !match) {
      throw new Error(matchError?.message ?? "Match introuvable");
    }

    const { data: responses, error: responseError } = await adminClient
      .from("response")
      .select("user_id")
      .eq("match_id", matchId);
    if (responseError) {
      throw new Error(responseError.message);
    }
    const respondedUserIds = new Set((responses ?? []).map((response) => response.user_id));
    return findSubscriptionsForPendingPlayers(match.team_id, respondedUserIds);
  },

  async sendPush(subscription: PushSubscriptionRecord, message) {
    try {
      await webpush.sendNotification(
        { endpoint: subscription.endpoint, keys: { p256dh: subscription.p256dh, auth: subscription.auth } },
        JSON.stringify(message),
      );
    } catch (error) {
      // Un abonnement expiré/invalide ne doit pas empêcher l'envoi aux autres destinataires
      // ni faire échouer le marquage "notifié" de l'Entraînement.
      console.error(`Échec d'envoi push (endpoint: ${subscription.endpoint.slice(0, 50)}...): ${error}`);
    }
  },

  async markNotified(trainingId) {
    const { error } = await adminClient.from("training").update({ notified: true }).eq("id", trainingId);
    if (error) {
      throw new Error(error.message);
    }
  },

  async markMatchNotified(matchId) {
    const { error } = await adminClient.from("match").update({ notified: true }).eq("id", matchId);
    if (error) {
      throw new Error(error.message);
    }
  },
};

Deno.serve(createHandler(deps));
