import { assertEquals } from "jsr:@std/assert@1";
import {
  buildMatchReminderMessage,
  buildReminderMessage,
  createHandler,
  isFridayInParis,
  isMatchWithinReminderWindow,
  isReminderWindowReached,
  isWithinSendingHours,
  type MatchDue,
  type PushSubscriptionRecord,
  type ReminderMessage,
  type SendRemindersDeps,
  type TrainingDue,
} from "./handler.ts";

// Vendredi 4 septembre 2026, 10h00 Europe/Paris (été, UTC+2) — dans la fenêtre d'envoi 8h-22h.
const FRIDAY_MORNING_PARIS = new Date("2026-09-04T08:00:00.000Z");
// Jeudi 3 septembre 2026, 10h00 Europe/Paris — même fenêtre d'envoi, mais pas vendredi.
const THURSDAY_MORNING_PARIS = new Date("2026-09-03T08:00:00.000Z");

function unusedDeps(): SendRemindersDeps {
  return {
    isAuthorizedCaller: () => true,
    now: () => FRIDAY_MORNING_PARIS,
    findTrainingsDueForCheck: () => {
      throw new Error("ne devrait pas être appelé");
    },
    findMatchesDueForCheck: () => {
      throw new Error("ne devrait pas être appelé");
    },
    findRecipientSubscriptions: () => {
      throw new Error("ne devrait pas être appelé");
    },
    findRecipientSubscriptionsForMatch: () => {
      throw new Error("ne devrait pas être appelé");
    },
    sendPush: () => {
      throw new Error("ne devrait pas être appelé");
    },
    markNotified: () => {
      throw new Error("ne devrait pas être appelé");
    },
    markMatchNotified: () => {
      throw new Error("ne devrait pas être appelé");
    },
  };
}

function authorizedRequest(): Request {
  return new Request("https://example.test/send-reminders", {
    method: "POST",
    headers: { Authorization: "Bearer le-secret" },
  });
}

Deno.test("isFridayInParis retourne true un vendredi (heure de Paris)", () => {
  assertEquals(isFridayInParis(FRIDAY_MORNING_PARIS), true);
});

Deno.test("isFridayInParis retourne false un jeudi (heure de Paris)", () => {
  assertEquals(isFridayInParis(THURSDAY_MORNING_PARIS), false);
});

Deno.test("isMatchWithinReminderWindow retourne true pour un Match dans les 7 jours à venir", () => {
  const now = FRIDAY_MORNING_PARIS;
  const startsAt = new Date(now.getTime() + 3 * 24 * 60 * 60 * 1000);
  assertEquals(isMatchWithinReminderWindow(now, startsAt), true);
});

Deno.test("isMatchWithinReminderWindow retourne false pour un Match déjà passé", () => {
  const now = FRIDAY_MORNING_PARIS;
  const startsAt = new Date(now.getTime() - 60 * 60 * 1000);
  assertEquals(isMatchWithinReminderWindow(now, startsAt), false);
});

Deno.test("isMatchWithinReminderWindow retourne false pour un Match au-delà de 7 jours", () => {
  const now = FRIDAY_MORNING_PARIS;
  const startsAt = new Date(now.getTime() + 8 * 24 * 60 * 60 * 1000);
  assertEquals(isMatchWithinReminderWindow(now, startsAt), false);
});

Deno.test("buildMatchReminderMessage nomme systématiquement la Compétition, avec jour/heure/adversaire dans le corps", () => {
  // Arrange
  const startsAt = new Date("2026-09-06T14:00:00.000Z"); // dimanche 16h Europe/Paris

  // Act
  const message = buildMatchReminderMessage(startsAt, "SM1", "Soultz");

  // Assert
  assertEquals(message, {
    title: "Match SM1",
    body: "Présent dimanche à 16h00 contre Soultz ?",
    url: "/matchs",
  });
});

Deno.test("buildMatchReminderMessage omet la clause 'contre' si l'adversaire est inconnu", () => {
  // Arrange
  const startsAt = new Date("2026-09-06T14:00:00.000Z"); // dimanche 16h Europe/Paris

  // Act
  const message = buildMatchReminderMessage(startsAt, "SM1", null);

  // Assert
  assertEquals(message.body, "Présent dimanche à 16h00 ?");
});

Deno.test("createHandler ne traite pas les Matchs en dehors du vendredi", async () => {
  // Arrange : jeudi, dans la fenêtre d'envoi — seul le jour change par rapport au cas nominal.
  const handle = createHandler({
    ...unusedDeps(),
    now: () => THURSDAY_MORNING_PARIS,
    findTrainingsDueForCheck: () => Promise.resolve([]),
  });

  // Act
  const response = await handle(authorizedRequest());
  const body = await response.json();

  // Assert : findMatchesDueForCheck n'est jamais appelé (throw dans unusedDeps) — un appel
  // malgré le jeudi ferait échouer le test via l'exception plutôt que via cette assertion.
  assertEquals(body, { notifiedCount: 0 });
});

Deno.test(
  "createHandler notifie chaque Match d'une Équipe indépendamment, avec son propre flag (multi-Compétitions)",
  async () => {
    // Arrange : deux Matchs de la même Équipe, Compétitions différentes (SM1/SM2), même semaine.
    const matches: MatchDue[] = [
      {
        id: "match-sm1",
        startsAt: new Date(FRIDAY_MORNING_PARIS.getTime() + 24 * 60 * 60 * 1000),
        competitionLabel: "SM1",
        opponent: "Soultz",
      },
      {
        id: "match-sm2",
        startsAt: new Date(FRIDAY_MORNING_PARIS.getTime() + 2 * 24 * 60 * 60 * 1000),
        competitionLabel: "SM2",
        opponent: "Vosges du Nord",
      },
    ];
    const subscription: PushSubscriptionRecord = { endpoint: "https://push.test/ep", p256dh: "p", auth: "a" };
    const sentMessagesByMatchId = new Map<string, ReminderMessage>();
    const notifiedMatchIds: string[] = [];

    const handle = createHandler({
      ...unusedDeps(),
      findTrainingsDueForCheck: () => Promise.resolve([]),
      findMatchesDueForCheck: () => Promise.resolve(matches),
      findRecipientSubscriptionsForMatch: () => Promise.resolve([subscription]),
      sendPush: (_sub, message) => {
        // Un seul Match "en cours" à la fois côté handler (boucle séquentielle) : le dernier
        // markMatchNotified pas encore appelé identifie le Match courant.
        const currentMatchId = matches.find((m) => !notifiedMatchIds.includes(m.id))!.id;
        sentMessagesByMatchId.set(currentMatchId, message);
        return Promise.resolve();
      },
      markMatchNotified: (matchId) => {
        notifiedMatchIds.push(matchId);
        return Promise.resolve();
      },
    });

    // Act
    const response = await handle(authorizedRequest());
    const body = await response.json();

    // Assert
    assertEquals(
      {
        notifiedCount: body.notifiedCount,
        notifiedMatchIds,
        sm1: sentMessagesByMatchId.get("match-sm1"),
        sm2: sentMessagesByMatchId.get("match-sm2"),
      },
      {
        notifiedCount: 2,
        notifiedMatchIds: ["match-sm1", "match-sm2"],
        sm1: { title: "Match SM1", body: "Présent samedi à 10h00 contre Soultz ?", url: "/matchs" },
        sm2: { title: "Match SM2", body: "Présent dimanche à 10h00 contre Vosges du Nord ?", url: "/matchs" },
      },
    );
  },
);

Deno.test("createHandler ne notifie pas un Match hors fenêtre 7 jours même un vendredi", async () => {
  // Arrange
  const tooFar: MatchDue = {
    id: "match-loin",
    startsAt: new Date(FRIDAY_MORNING_PARIS.getTime() + 10 * 24 * 60 * 60 * 1000),
    competitionLabel: "SM1",
    opponent: "Soultz",
  };
  let markNotifiedCalled = false;

  const handle = createHandler({
    ...unusedDeps(),
    findTrainingsDueForCheck: () => Promise.resolve([]),
    findMatchesDueForCheck: () => Promise.resolve([tooFar]),
    markMatchNotified: () => {
      markNotifiedCalled = true;
      return Promise.resolve();
    },
  });

  // Act
  const response = await handle(authorizedRequest());
  const body = await response.json();

  // Assert
  assertEquals({ notifiedCount: body.notifiedCount, markNotifiedCalled }, { notifiedCount: 0, markNotifiedCalled: false });
});

// Tests pré-existants (issue #102), conservés pour couvrir la non-régression de la
// fenêtre horaire/Entraînement partagée avec la nouvelle logique Match.

Deno.test("isWithinSendingHours refuse en dehors de 8h-22h Europe/Paris", () => {
  const tooEarly = new Date("2026-09-04T05:00:00.000Z"); // 7h Europe/Paris
  assertEquals(isWithinSendingHours(tooEarly), false);
});

// Régression : le fuseau "fr-FR" suffixe l'heure formatée (ex. "10 h") selon la version ICU du
// runtime, ce que `Number()` transformait en NaN — isWithinSendingHours retournait donc toujours
// false, y compris pendant la fenêtre 8h-22h (cron #102 silencieusement inopérant).
Deno.test("isWithinSendingHours accepte dans la fenêtre 8h-22h Europe/Paris", () => {
  assertEquals(isWithinSendingHours(FRIDAY_MORNING_PARIS), true);
});

Deno.test("isReminderWindowReached refuse plus de 2h avant le Rdv", () => {
  const startsAt = new Date("2026-09-04T20:00:00.000Z");
  const tooEarly = new Date(startsAt.getTime() - 3 * 60 * 60 * 1000);
  assertEquals(isReminderWindowReached(tooEarly, startsAt), false);
});

Deno.test("buildReminderMessage : titre statique sans Libellé, jour/heure dans le corps", () => {
  const startsAt = new Date("2026-09-04T18:00:00.000Z"); // vendredi 20h Europe/Paris
  const message = buildReminderMessage(startsAt, null);
  assertEquals(message, { title: "Entraînement", body: "Présent vendredi 20h00 ?", url: "/entrainements" });
});

Deno.test("buildReminderMessage : le Libellé remplace « Entraînement » dans le titre, corps inchangé", () => {
  // Arrange
  const startsAt = new Date("2026-09-04T18:00:00.000Z"); // vendredi 20h Europe/Paris

  // Act
  const message = buildReminderMessage(startsAt, "Match amical interne");

  // Assert
  assertEquals(message, { title: "Match amical interne", body: "Présent vendredi 20h00 ?", url: "/entrainements" });
});

Deno.test("createHandler retourne 200 avec notifiedCount:0 en dehors des heures d'envoi", async () => {
  // Arrange
  const outOfHours = new Date("2026-09-04T05:00:00.000Z"); // 7h Europe/Paris
  const handle = createHandler({ ...unusedDeps(), now: () => outOfHours });

  // Act
  const response = await handle(authorizedRequest());
  const body = await response.json();

  // Assert
  assertEquals({ status: response.status, body }, { status: 200, body: { notifiedCount: 0 } });
});

Deno.test("un Training dû déclenche bien l'envoi et le marquage (non-régression #102)", async () => {
  // Arrange
  const training: TrainingDue = {
    id: "training-1",
    startsAt: new Date(FRIDAY_MORNING_PARIS.getTime() + 30 * 60 * 1000),
    label: null,
  };
  const subscription: PushSubscriptionRecord = { endpoint: "https://push.test/ep", p256dh: "p", auth: "a" };
  let notifiedId = "";

  const handle = createHandler({
    ...unusedDeps(),
    findTrainingsDueForCheck: () => Promise.resolve([training]),
    findMatchesDueForCheck: () => Promise.resolve([]),
    findRecipientSubscriptions: () => Promise.resolve([subscription]),
    sendPush: () => Promise.resolve(),
    markNotified: (id) => {
      notifiedId = id;
      return Promise.resolve();
    },
  });

  // Act
  const response = await handle(authorizedRequest());
  const body = await response.json();

  // Assert
  assertEquals({ notifiedCount: body.notifiedCount, notifiedId }, { notifiedCount: 1, notifiedId: "training-1" });
});
