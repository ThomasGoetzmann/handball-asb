// Edge Function "send-test-reminder" : outil de test manuel, à appeler soi-même (curl) pour
// vérifier qu'une notification "rappel non-répondants" (issues #102 Entraînement, #103 Match)
// s'affiche correctement sur un appareil réel, sans attendre le passage du job pg_cron.
//
// Ne fait JAMAIS ce que fait send-reminders : ne pose jamais `notified`, ne filtre pas par
// Réponse déjà donnée — un test répété ne doit jamais supprimer un vrai rappel automatique à
// venir pour le destinataire testé.
//
// Auth : même secret partagé CRON_SECRET que send-reminders (déjà configuré sur le projet),
// jamais de JWT utilisateur.
//
// Usage (voir README pour la marche à suivre complète) :
//   curl -X POST "$URL/functions/v1/send-test-reminder?email=joueur@example.test" \
//     -H "Authorization: Bearer $CRON_SECRET"
// Paramètres :
//   email  (obligatoire) — destinataire du test.
//   type   (optionnel, défaut "match") — "match" ou "training".
//   rdvId  (optionnel, défaut : le prochain Match/Entraînement à venir non annulé d'une Équipe
//          où le destinataire est Joueur actif) — force un Rdv précis.
import "jsr:@supabase/functions-js/edge-runtime.d.ts";
import { createClient } from "jsr:@supabase/supabase-js@2";
import * as webpush from "npm:web-push@4";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;
const CRON_SECRET = Deno.env.get("CRON_SECRET")!;
const VAPID_PUBLIC_KEY = Deno.env.get("VAPID_PUBLIC_KEY")!;
const VAPID_PRIVATE_KEY = Deno.env.get("VAPID_PRIVATE_KEY")!;
const VAPID_SUBJECT = Deno.env.get("VAPID_SUBJECT")!;

webpush.setVapidDetails(VAPID_SUBJECT, VAPID_PUBLIC_KEY, VAPID_PRIVATE_KEY);

const adminClient = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY);

const JSON_HEADERS = { "Content-Type": "application/json" };

// Copie volontairement dupliquée du format des messages de send-reminders/handler.ts (source de
// vérité) : un outil de test doit rester déployable indépendamment, mais toute évolution du
// format là-bas doit être reportée ici pour que le test reste représentatif.
const WEEKDAY_FORMATTER = new Intl.DateTimeFormat("fr-FR", { timeZone: "Europe/Paris", weekday: "long" });
const TIME_FORMATTER = new Intl.DateTimeFormat("fr-FR", {
  timeZone: "Europe/Paris",
  hour: "2-digit",
  minute: "2-digit",
});

function buildReminderMessage(startsAt: Date) {
  const time = TIME_FORMATTER.format(startsAt).replace(":", "h");
  return {
    title: "Entraînement",
    body: `Présent ${WEEKDAY_FORMATTER.format(startsAt)} ${time} ?`,
    url: "/entrainements",
  };
}

function buildMatchReminderMessage(startsAt: Date, competitionLabel: string, opponent: string | null) {
  const time = TIME_FORMATTER.format(startsAt).replace(":", "h");
  const opponentSuffix = opponent ? ` contre ${opponent}` : "";
  return {
    title: `Match ${competitionLabel}`,
    body: `Présent ${WEEKDAY_FORMATTER.format(startsAt)} à ${time}${opponentSuffix} ?`,
    url: "/matchs",
  };
}

Deno.serve(async (req: Request) => {
  if (req.method !== "POST") {
    return new Response(JSON.stringify({ error: "Méthode non supportée" }), { status: 405, headers: JSON_HEADERS });
  }

  if (req.headers.get("Authorization") !== `Bearer ${CRON_SECRET}`) {
    return new Response(JSON.stringify({ error: "Non autorisé" }), { status: 401, headers: JSON_HEADERS });
  }

  const url = new URL(req.url);
  const email = url.searchParams.get("email");
  const type = url.searchParams.get("type") ?? "match";
  const rdvId = url.searchParams.get("rdvId");

  if (!email) {
    return new Response(JSON.stringify({ error: "Paramètre 'email' obligatoire" }), {
      status: 400,
      headers: JSON_HEADERS,
    });
  }
  if (type !== "match" && type !== "training") {
    return new Response(JSON.stringify({ error: "Paramètre 'type' invalide (attendu: match|training)" }), {
      status: 400,
      headers: JSON_HEADERS,
    });
  }

  const { data: userRows, error: userError } = await adminClient.rpc("get_user_by_email", { p_email: email });
  if (userError) {
    return new Response(JSON.stringify({ error: userError.message }), { status: 500, headers: JSON_HEADERS });
  }
  const userId = userRows?.[0]?.id;
  if (!userId) {
    return new Response(JSON.stringify({ error: `Aucun Utilisateur pour l'email ${email}` }), {
      status: 404,
      headers: JSON_HEADERS,
    });
  }

  const { data: subscriptions, error: subscriptionsError } = await adminClient
    .from("push_subscriptions")
    .select("endpoint, p256dh, auth")
    .eq("user_id", userId);
  if (subscriptionsError) {
    return new Response(JSON.stringify({ error: subscriptionsError.message }), { status: 500, headers: JSON_HEADERS });
  }
  if (!subscriptions || subscriptions.length === 0) {
    return new Response(JSON.stringify({ error: `Aucun abonnement push pour ${email}` }), {
      status: 404,
      headers: JSON_HEADERS,
    });
  }

  let message: { title: string; body: string; url: string };
  let resolvedRdvId: string;

  if (type === "match") {
    const query = adminClient.from("match").select("id, starts_at, opponent, competition:competition_id(label)");
    const { data: match, error: matchError } = rdvId
      ? await query.eq("id", rdvId).single()
      : await query
          .eq("cancelled", false)
          .not("starts_at", "is", null)
          .gte("starts_at", new Date().toISOString())
          .in(
            "team_id",
            (
              await adminClient
                .from("membership")
                .select("team_id, role_id!inner(name)")
                .eq("user_id", userId)
                .eq("role_id.name", "player")
                .is("end_date", null)
            ).data?.map((m) => m.team_id) ?? [],
          )
          .order("starts_at", { ascending: true })
          .limit(1)
          .single();
    if (matchError || !match) {
      return new Response(JSON.stringify({ error: matchError?.message ?? "Aucun Match à venir pour ce test" }), {
        status: 404,
        headers: JSON_HEADERS,
      });
    }
    const competitionLabel = (match.competition as unknown as { label: string } | null)?.label ?? "";
    message = buildMatchReminderMessage(new Date(match.starts_at as string), competitionLabel, match.opponent as string | null);
    resolvedRdvId = match.id;
  } else {
    const query = adminClient.from("training").select("id, starts_at, label");
    const { data: training, error: trainingError } = rdvId
      ? await query.eq("id", rdvId).single()
      : await query
          .eq("cancelled", false)
          .gte("starts_at", new Date().toISOString())
          .in(
            "team_id",
            (
              await adminClient
                .from("membership")
                .select("team_id, role_id!inner(name)")
                .eq("user_id", userId)
                .eq("role_id.name", "player")
                .is("end_date", null)
            ).data?.map((m) => m.team_id) ?? [],
          )
          .order("starts_at", { ascending: true })
          .limit(1)
          .single();
    if (trainingError || !training) {
      return new Response(
        JSON.stringify({ error: trainingError?.message ?? "Aucun Entraînement à venir pour ce test" }),
        { status: 404, headers: JSON_HEADERS },
      );
    }
    message = buildReminderMessage(new Date(training.starts_at as string), training.label as string | null);
    resolvedRdvId = training.id;
  }

  let sentCount = 0;
  for (const subscription of subscriptions) {
    try {
      await webpush.sendNotification(
        { endpoint: subscription.endpoint, keys: { p256dh: subscription.p256dh, auth: subscription.auth } },
        JSON.stringify(message),
      );
      sentCount++;
    } catch (error) {
      console.error(`Échec d'envoi push (endpoint: ${subscription.endpoint.slice(0, 50)}...): ${error}`);
    }
  }

  return new Response(
    JSON.stringify({ type, rdvId: resolvedRdvId, message, sentCount, subscriptionCount: subscriptions.length }),
    { status: 200, headers: JSON_HEADERS },
  );
});
