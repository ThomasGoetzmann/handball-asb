// Logique pure de l'Edge Function "notify-selection" (Notification de Sélection, issue #203),
// isolée de son câblage Supabase (`index.ts`) pour rester testable sans stack Supabase réelle.

const JSON_HEADERS = { "Content-Type": "application/json" };

const CORS_HEADERS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

function jsonResponse(body: unknown, status: number): Response {
  return new Response(JSON.stringify(body), { status, headers: { ...JSON_HEADERS, ...CORS_HEADERS } });
}

export interface MatchInfo {
  startsAt: Date | null;
  cancelled: boolean;
  competitionLabel: string;
}

export interface SelectionState {
  // Présents sélectionnés.
  selectedUserIds: string[];
  // Tous les Présents, sélectionnés ou non.
  presentUserIds: string[];
  // Utilisateurs ayant une Adhésion Entraîneur sur l'Équipe du Match : jamais destinataires.
  coachUserIds: string[];
  // Joueurs actuellement informés d'être Sélectionnés (table selection_notification).
  notifiedUserIds: string[];
}

export interface NotificationMessage {
  title: string;
  body: string;
  url: string;
}

export interface NotifySelectionDeps {
  // L'appelant (JWT) a-t-il gerer_selection_match sur l'Équipe de ce Match ?
  isAuthorizedCaller(jwt: string, matchId: string): Promise<boolean>;
  now(): Date;
  loadMatch(matchId: string): Promise<MatchInfo | null>;
  loadSelection(matchId: string): Promise<SelectionState>;
  // Réserve avant d'envoyer (insert on conflict do nothing) : renvoie les seuls Joueurs
  // réellement insérés par cet appel.
  reserveNotified(matchId: string, userIds: string[]): Promise<string[]>;
  // Delete ... returning : renvoie les seuls Joueurs dont la ligne existait.
  releaseNotified(matchId: string, userIds: string[]): Promise<string[]>;
  sendPush(userIds: string[], message: NotificationMessage): Promise<void>;
}

const WEEKDAY_FORMATTER = new Intl.DateTimeFormat("fr-FR", { timeZone: "Europe/Paris", weekday: "long" });
const TIME_FORMATTER = new Intl.DateTimeFormat("fr-FR", {
  timeZone: "Europe/Paris",
  hour: "2-digit",
  minute: "2-digit",
});

function buildMessage(prefix: string, startsAt: Date, competitionLabel: string): NotificationMessage {
  const time = TIME_FORMATTER.format(startsAt).replace(":", "h");
  return {
    title: "Sélection",
    body: `${prefix} ${competitionLabel} ${WEEKDAY_FORMATTER.format(startsAt)} ${time}`,
    url: "/matchs",
  };
}

export function createHandler(deps: NotifySelectionDeps) {
  return async function handleNotifySelectionRequest(req: Request): Promise<Response> {
    if (req.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: CORS_HEADERS });
    }

    if (req.method !== "POST") {
      return jsonResponse({ error: "Méthode non supportée" }, 405);
    }

    const authHeader = req.headers.get("Authorization");
    if (!authHeader) {
      return jsonResponse({ error: "Authorization requis" }, 401);
    }

    let matchId: string | undefined;
    try {
      const body = await req.json();
      matchId = typeof body?.matchId === "string" ? body.matchId : undefined;
    } catch {
      // body absent/invalide — géré ci-dessous (matchId manquant)
    }

    if (!matchId) {
      return jsonResponse({ error: "matchId requis" }, 400);
    }

    const jwt = authHeader.replace(/^Bearer\s+/i, "");
    if (!await deps.isAuthorizedCaller(jwt, matchId)) {
      return jsonResponse({ error: "Réservé à l'Entraîneur de l'Équipe" }, 403);
    }

    const match = await deps.loadMatch(matchId);
    if (!match) {
      return jsonResponse({ error: "Match introuvable" }, 404);
    }

    if (match.cancelled || match.startsAt === null || match.startsAt <= deps.now()) {
      return jsonResponse({ error: "La Sélection de ce Match n'est plus modifiable" }, 409);
    }

    const loaded = await deps.loadSelection(matchId);

    // Un Entraîneur n'est jamais destinataire : traité comme un Joueur absent.
    const isPlayer = (id: string) => !loaded.coachUserIds.includes(id);
    const state = {
      ...loaded,
      selectedUserIds: loaded.selectedUserIds.filter(isPlayer),
      presentUserIds: loaded.presentUserIds.filter(isPlayer),
    };

    const toSelect = state.selectedUserIds.filter((id) => !state.notifiedUserIds.includes(id));
    const selected = await deps.reserveNotified(matchId, toSelect);
    if (selected.length > 0) {
      await deps.sendPush(selected, buildMessage("Sélectionné", match.startsAt!, match.competitionLabel));
    }

    const toRemove = state.notifiedUserIds.filter(
      (id) => state.presentUserIds.includes(id) && !state.selectedUserIds.includes(id),
    );
    const removed = await deps.releaseNotified(matchId, toRemove);
    if (removed.length > 0) {
      await deps.sendPush(removed, buildMessage("Retiré de la sélection", match.startsAt!, match.competitionLabel));
    }

    // Plus Présents : retirés du suivi en silence.
    const toForget = state.notifiedUserIds.filter((id) => !state.presentUserIds.includes(id));
    await deps.releaseNotified(matchId, toForget);

    const notifiedCount = selected.length + removed.length;
    const message = notifiedCount === 0
      ? "Les joueurs sont déjà tous prévenus"
      : `${notifiedCount} joueur${notifiedCount > 1 ? "s" : ""} prévenu${notifiedCount > 1 ? "s" : ""}`;
    return jsonResponse({ notifiedCount, message }, 200);
  };
}
