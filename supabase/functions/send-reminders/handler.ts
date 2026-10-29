// Logique pure de l'Edge Function "send-reminders" (rappel automatique aux non-répondants,
// issues #102 Entraînement et #103 Match), isolée de son câblage Supabase (`index.ts`) pour
// rester testable sans stack Supabase réelle — même convention que create-user (#75).
//
// Déclenchée par pg_cron toutes les heures, 24h/24, via pg_net — jamais par un utilisateur :
// l'autorisation se fait par secret partagé (CRON_SECRET), pas par JWT. La fenêtre horaire
// 8h-22h Europe/Paris de la spec est vérifiée ici (pas dans l'expression cron elle-même, qui
// tourne en UTC et gérerait mal le changement heure d'été/hiver).

const JSON_HEADERS = { "Content-Type": "application/json" };

export interface TrainingDue {
  id: string;
  startsAt: Date;
  label: string | null;
}

// Une ligne par Match non notifié à venir (pas seulement le premier par Équipe, contrairement à
// TrainingDue) : chaque Match reçoit sa propre notification, même plusieurs pour la même Équipe
// la même semaine si elle joue dans plusieurs Compétitions (issue #103).
export interface MatchDue {
  id: string;
  startsAt: Date;
  competitionLabel: string;
  opponent: string | null;
}

export interface PushSubscriptionRecord {
  endpoint: string;
  p256dh: string;
  auth: string;
}

export interface ReminderMessage {
  title: string;
  body: string;
  url: string;
}

export interface SendRemindersDeps {
  // Le secret reçu correspond-il à CRON_SECRET (déclenchement légitime par pg_cron) ?
  isAuthorizedCaller(authHeader: string | null): boolean;

  // Heure d'exécution du job — injectée (plutôt que `new Date()` en dur) pour rester testable
  // indépendamment de l'horloge réelle.
  now(): Date;

  // Pour chaque Équipe ayant un Entraînement à venir non notifié, le premier d'entre eux
  // (une ligne par Équipe ; les Équipes sans Entraînement à venir n'apparaissent pas).
  findTrainingsDueForCheck(now: Date): Promise<TrainingDue[]>;

  // Tous les Matchs non notifiés dont la date est connue, toutes Équipes confondues (le
  // handler filtre ensuite par fenêtre 7 jours via isMatchWithinReminderWindow) — contrairement
  // à findTrainingsDueForCheck, pas de déduplication par Équipe (issue #103).
  findMatchesDueForCheck(now: Date): Promise<MatchDue[]>;

  // Abonnements push (issue #101) des Adhésions actives Rôle Joueur de l'Équipe de ce
  // Training, sans Réponse à ce Training.
  findRecipientSubscriptions(trainingId: string): Promise<PushSubscriptionRecord[]>;

  // Idem pour un Match, sans Réponse à ce Match précis.
  findRecipientSubscriptionsForMatch(matchId: string): Promise<PushSubscriptionRecord[]>;

  sendPush(subscription: PushSubscriptionRecord, message: ReminderMessage): Promise<void>;

  markNotified(trainingId: string): Promise<void>;

  markMatchNotified(matchId: string): Promise<void>;
}

// La spec ne programme le job qu'entre 8h et 22h Europe/Paris (§102) — vérifié ici plutôt que
// dans l'expression cron pour rester correct pendant le changement heure d'été/hiver.
export function isWithinSendingHours(now: Date): boolean {
  // parseInt (pas Number) : le fuseau "fr-FR" ajoute un suffixe (ex. "10 h") selon la version
  // ICU du runtime, que Number() rejette en NaN — parseInt reste robuste face à ce suffixe.
  const parisHour = parseInt(
    new Intl.DateTimeFormat("fr-FR", { timeZone: "Europe/Paris", hour: "2-digit", hourCycle: "h23" }).format(now),
    10,
  );
  return parisHour >= 8 && parisHour < 22;
}

// Fenêtre de rappel : 2h avant le Rdv, et seulement le jour même (Europe/Paris) — un
// Entraînement matinal ne doit pas déclencher un rappel la veille au soir (issue #102). Le
// Rdv ne doit pas non plus avoir déjà commencé (job en retard après une interruption).
export function isReminderWindowReached(now: Date, startsAt: Date): boolean {
  const windowStart = new Date(startsAt.getTime() - 2 * 60 * 60 * 1000);
  if (now < windowStart || now >= startsAt) {
    return false;
  }

  const parisDate = (date: Date) =>
    new Intl.DateTimeFormat("fr-FR", { timeZone: "Europe/Paris", dateStyle: "short" }).format(date);
  return parisDate(now) === parisDate(startsAt);
}

// Rappel Match (issue #103) : déclenché uniquement le vendredi (Europe/Paris), dans la même
// fenêtre pg_cron 8h-22h que le rappel Entraînement.
export function isFridayInParis(now: Date): boolean {
  const weekday = new Intl.DateTimeFormat("en-US", { timeZone: "Europe/Paris", weekday: "short" }).format(now);
  return weekday === "Fri";
}

// Fenêtre de rappel Match (spec #103) : tous les Matchs dont la date tombe dans les 7 jours qui
// suivent — contrairement à l'Entraînement, pas de fenêtre resserrée à 2h avant/jour même.
export function isMatchWithinReminderWindow(now: Date, startsAt: Date): boolean {
  const sevenDaysLater = new Date(now.getTime() + 7 * 24 * 60 * 60 * 1000);
  return startsAt >= now && startsAt <= sevenDaysLater;
}

const WEEKDAY_FORMATTER = new Intl.DateTimeFormat("fr-FR", { timeZone: "Europe/Paris", weekday: "long" });
const TIME_FORMATTER = new Intl.DateTimeFormat("fr-FR", {
  timeZone: "Europe/Paris",
  hour: "2-digit",
  minute: "2-digit",
});

// Contenu du message (spec issue #102, affiné ensuite) : titre "Entraînement" ou, s'il existe,
// le Libellé de l'Entraînement ; jour/heure dans le corps. Heure au format "20h00" (même convention que le Match, cf. buildMatchReminderMessage).
// Le lien pointe sur l'écran des Entraînements (/entrainements) — pas de route par id (cf.
// Trainings.razor).
export function buildReminderMessage(startsAt: Date, label: string | null): ReminderMessage {
  const time = TIME_FORMATTER.format(startsAt).replace(":", "h");
  return {
    title: label ?? "Entraînement",
    body: `Présent ${WEEKDAY_FORMATTER.format(startsAt)} ${time} ?`,
    url: "/entrainements",
  };
}

// Contenu du message Match (spec issue #103, affiné ensuite) : titre = Compétition seule (nommée
// systématiquement, pas seulement en cas de conflit détecté) ; jour/heure/adversaire dans le
// corps. Heure au format "20h00" (remplace le ":" du formatteur, pas de suffixe ICU fiable pour
// un format heure+minute direct — cf. isWithinSendingHours pour le format heure seule).
// Adversaire omis du corps si inconnu (Match saisi sans adversaire renseigné). Le lien pointe sur
// l'écran des Matchs (/matchs — cf. Matches.razor), pas de route par id.
export function buildMatchReminderMessage(
  startsAt: Date,
  competitionLabel: string,
  opponent: string | null,
): ReminderMessage {
  const time = TIME_FORMATTER.format(startsAt).replace(":", "h");
  const opponentSuffix = opponent ? ` contre ${opponent}` : "";
  return {
    title: `Match ${competitionLabel}`,
    body: `Présent ${WEEKDAY_FORMATTER.format(startsAt)} à ${time}${opponentSuffix} ?`,
    url: "/matchs",
  };
}

export function createHandler(deps: SendRemindersDeps) {
  return async function handleSendRemindersRequest(req: Request): Promise<Response> {
    if (req.method !== "POST") {
      return new Response(JSON.stringify({ error: "Méthode non supportée" }), {
        status: 405,
        headers: JSON_HEADERS,
      });
    }

    if (!deps.isAuthorizedCaller(req.headers.get("Authorization"))) {
      return new Response(JSON.stringify({ error: "Non autorisé" }), {
        status: 401,
        headers: JSON_HEADERS,
      });
    }

    const now = deps.now();
    if (!isWithinSendingHours(now)) {
      return new Response(JSON.stringify({ notifiedCount: 0 }), { status: 200, headers: JSON_HEADERS });
    }

    let notifiedCount = 0;

    const trainings = await deps.findTrainingsDueForCheck(now);
    for (const training of trainings) {
      if (!isReminderWindowReached(now, training.startsAt)) {
        continue;
      }

      const message = buildReminderMessage(training.startsAt, training.label);
      const subscriptions = await deps.findRecipientSubscriptions(training.id);
      for (const subscription of subscriptions) {
        await deps.sendPush(subscription, message);
      }

      await deps.markNotified(training.id);
      notifiedCount++;
    }

    if (isFridayInParis(now)) {
      const matches = await deps.findMatchesDueForCheck(now);
      for (const match of matches) {
        if (!isMatchWithinReminderWindow(now, match.startsAt)) {
          continue;
        }

        const message = buildMatchReminderMessage(match.startsAt, match.competitionLabel, match.opponent);
        const subscriptions = await deps.findRecipientSubscriptionsForMatch(match.id);
        for (const subscription of subscriptions) {
          await deps.sendPush(subscription, message);
        }

        await deps.markMatchNotified(match.id);
        notifiedCount++;
      }
    }

    return new Response(JSON.stringify({ notifiedCount }), { status: 200, headers: JSON_HEADERS });
  };
}
