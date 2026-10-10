import { assertEquals } from "jsr:@std/assert@1";
import { createHandler, type NotifySelectionDeps } from "./handler.ts";

const MATCH_ID = "match-1";

// Samedi 12 septembre 2026, 20h00 à Paris (UTC+2).
const STARTS_AT = new Date("2026-09-12T18:00:00Z");
const NOW = new Date("2026-09-10T09:00:00Z");

interface World {
  selected?: string[];
  presentNotSelected?: string[];
  coaches?: string[];
  notified?: string[];
  authorized?: boolean;
  match?: { startsAt: Date | null; cancelled: boolean; competitionLabel: string } | null;
}

interface Sent {
  userIds: string[];
  title: string;
  body: string;
  url: string;
}

// Monde factice : `notified` joue le rôle de la table selection_notification, avec les
// mêmes garanties d'atomicité que Postgres (insert ... on conflict do nothing, delete ... returning).
function fakeDeps(world: World = {}) {
  const notified = new Set(world.notified ?? []);
  const sent: Sent[] = [];

  const deps: NotifySelectionDeps = {
    isAuthorizedCaller: () => Promise.resolve(world.authorized ?? true),
    now: () => NOW,
    loadMatch: () =>
      Promise.resolve(
        world.match === undefined
          ? { startsAt: STARTS_AT, cancelled: false, competitionLabel: "SM1" }
          : world.match,
      ),
    loadSelection: () =>
      Promise.resolve({
        selectedUserIds: world.selected ?? [],
        presentUserIds: [...(world.selected ?? []), ...(world.presentNotSelected ?? [])],
        coachUserIds: world.coaches ?? [],
        notifiedUserIds: [...notified],
      }),
    reserveNotified: (_matchId, userIds) => {
      const inserted = userIds.filter((id) => !notified.has(id));
      inserted.forEach((id) => notified.add(id));
      return Promise.resolve(inserted);
    },
    releaseNotified: (_matchId, userIds) => {
      const deleted = userIds.filter((id) => notified.has(id));
      deleted.forEach((id) => notified.delete(id));
      return Promise.resolve(deleted);
    },
    sendPush: (userIds, message) => {
      sent.push({ userIds, ...message });
      return Promise.resolve();
    },
  };

  return { deps, sent, notified };
}

function notifyRequest(body: unknown = { matchId: MATCH_ID }) {
  return new Request("https://example.test/notify-selection", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify(body),
  });
}

Deno.test("un Joueur nouvellement Sélectionné reçoit « Sélectionné <Compétition> <jour> <heure> » avec le lien /matchs", async () => {
  // Arrange
  const { deps, sent } = fakeDeps({ selected: ["joueur-1"] });
  const handle = createHandler(deps);

  // Act
  const response = await handle(notifyRequest());

  // Assert
  assertEquals(response.status, 200);
  assertEquals(sent, [
    { userIds: ["joueur-1"], title: "Sélection", body: "Sélectionné SM1 samedi 20h00", url: "/matchs" },
  ]);
});

Deno.test("un Joueur décoché mais toujours Présent, déjà notifié, reçoit « Retiré de la sélection … »", async () => {
  // Arrange
  const { deps, sent } = fakeDeps({ presentNotSelected: ["joueur-1"], notified: ["joueur-1"] });
  const handle = createHandler(deps);

  // Act
  await handle(notifyRequest());

  // Assert
  assertEquals(sent, [
    { userIds: ["joueur-1"], title: "Sélection", body: "Retiré de la sélection SM1 samedi 20h00", url: "/matchs" },
  ]);
});

Deno.test("un Joueur déjà notifié qui passe Absent ne reçoit rien et sort du suivi", async () => {
  // Arrange
  const { deps, sent, notified } = fakeDeps({ notified: ["joueur-1"] });
  const handle = createHandler(deps);

  // Act
  await handle(notifyRequest());

  // Assert
  assertEquals({ sent, notified: [...notified] }, { sent: [], notified: [] });
});

Deno.test("un Utilisateur avec une Adhésion Entraîneur sur l'Équipe n'est jamais notifié", async () => {
  // Arrange
  const { deps, sent } = fakeDeps({ selected: ["joueur-1", "coach-joueur"], coaches: ["coach-joueur"] });
  const handle = createHandler(deps);

  // Act
  await handle(notifyRequest());

  // Assert
  assertEquals(sent.map((s) => s.userIds), [["joueur-1"]]);
});

Deno.test("le message de succès indique « N joueurs prévenus »", async () => {
  // Arrange
  const { deps } = fakeDeps({ selected: ["joueur-1", "joueur-2"], presentNotSelected: ["joueur-3"], notified: ["joueur-3"] });
  const handle = createHandler(deps);

  // Act
  const response = await handle(notifyRequest());

  // Assert
  assertEquals(await response.json(), { notifiedCount: 3, message: "3 joueurs prévenus" });
});

Deno.test("un second clic sans changement répond « Les joueurs sont déjà tous prévenus » et n'envoie rien", async () => {
  // Arrange
  const { deps, sent } = fakeDeps({ selected: ["joueur-1"] });
  const handle = createHandler(deps);
  await handle(notifyRequest());
  sent.length = 0;

  // Act
  const response = await handle(notifyRequest());

  // Assert
  assertEquals({ body: await response.json(), sent }, {
    body: { notifiedCount: 0, message: "Les joueurs sont déjà tous prévenus" },
    sent: [],
  });
});

Deno.test("deux appels simultanés n'envoient jamais deux fois la même notification au même Joueur", async () => {
  // Arrange
  const { deps, sent } = fakeDeps({ selected: ["joueur-1"], presentNotSelected: ["joueur-2"], notified: ["joueur-2"] });
  const handle = createHandler(deps);

  // Act
  await Promise.all([handle(notifyRequest()), handle(notifyRequest())]);

  // Assert
  assertEquals(sent.map((s) => [s.body, s.userIds]), [
    ["Sélectionné SM1 samedi 20h00", ["joueur-1"]],
    ["Retiré de la sélection SM1 samedi 20h00", ["joueur-2"]],
  ]);
});

Deno.test("un Joueur coché puis décoché avant tout envoi ne reçoit rien", async () => {
  // Arrange
  const { deps, sent } = fakeDeps({ presentNotSelected: ["joueur-1"] });
  const handle = createHandler(deps);

  // Act
  await handle(notifyRequest());

  // Assert
  assertEquals(sent, []);
});

Deno.test("répond 403 et n'envoie rien à un appelant sans gerer_selection_match", async () => {
  // Arrange
  const { deps, sent, notified } = fakeDeps({ authorized: false, selected: ["joueur-1"] });
  const handle = createHandler(deps);

  // Act
  const response = await handle(notifyRequest());

  // Assert
  assertEquals({ status: response.status, sent, notified: [...notified] }, { status: 403, sent: [], notified: [] });
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(fakeDeps().deps);
  const request = new Request("https://example.test/notify-selection", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 401 si l'en-tête Authorization est absent", async () => {
  // Arrange
  const handle = createHandler(fakeDeps().deps);
  const request = new Request("https://example.test/notify-selection", {
    method: "POST",
    body: JSON.stringify({ matchId: MATCH_ID }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 401);
});

Deno.test("répond 400 si matchId est absent du corps", async () => {
  // Arrange
  const handle = createHandler(fakeDeps().deps);

  // Act
  const response = await handle(notifyRequest({}));

  // Assert
  assertEquals(response.status, 400);
});

for (
  const [scenario, match] of [
    ["annulé", { startsAt: STARTS_AT, cancelled: true, competitionLabel: "SM1" }],
    ["sans date", { startsAt: null, cancelled: false, competitionLabel: "SM1" }],
    ["déjà commencé", { startsAt: new Date("2026-09-10T08:00:00Z"), cancelled: false, competitionLabel: "SM1" }],
  ] as const
) {
  Deno.test(`répond 409 et n'envoie rien pour un Match ${scenario} (Sélection non modifiable)`, async () => {
    // Arrange
    const { deps, sent, notified } = fakeDeps({ match, selected: ["joueur-1"] });
    const handle = createHandler(deps);

    // Act
    const response = await handle(notifyRequest());

    // Assert
    assertEquals({ status: response.status, sent, notified: [...notified] }, { status: 409, sent: [], notified: [] });
  });
}

Deno.test("répond 404 si le Match est introuvable", async () => {
  // Arrange
  const handle = createHandler(fakeDeps({ match: null }).deps);

  // Act
  const response = await handle(notifyRequest());

  // Assert
  assertEquals(response.status, 404);
});

Deno.test("répond 204 à une requête de préflight CORS (OPTIONS)", async () => {
  // Arrange
  const handle = createHandler(fakeDeps().deps);
  const request = new Request("https://example.test/notify-selection", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("la réponse de succès porte l'en-tête CORS (appel depuis l'app Blazor)", async () => {
  // Arrange
  const handle = createHandler(fakeDeps({ selected: ["joueur-1"] }).deps);

  // Act
  const response = await handle(notifyRequest());

  // Assert
  assertEquals(response.headers.get("Access-Control-Allow-Origin"), "*");
});
