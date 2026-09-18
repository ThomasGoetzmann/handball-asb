import { assertEquals } from "jsr:@std/assert@1";
import { createHandler } from "./handler.ts";

// Deps factices : aucun des deux appels externes n'est censé être atteint
// par une requête de préflight CORS.
function unusedDeps() {
  return {
    isAuthorizedCaller: () => {
      throw new Error("ne devrait pas être appelé");
    },
    createUser: () => {
      throw new Error("ne devrait pas être appelé");
    },
  };
}

// Un corps de requête valide minimal : au moins un Rôle (ici Bénévole), condition requise
// depuis la réécriture atomique (issue #181).
function validBody(overrides: Record<string, unknown> = {}) {
  return {
    email: "joueur@example.test",
    displayName: "Jojo",
    playerTeamIds: [],
    coachTeamIds: [],
    globalRoles: ["volunteer"],
    ...overrides,
  };
}

Deno.test("répond 204 à une requête de préflight CORS (OPTIONS)", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/create-user", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/create-user", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 401 si l'en-tête Authorization est absent", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/create-user", {
    method: "POST",
    body: JSON.stringify({ email: "joueur@example.test", displayName: "Jojo" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 401);
});

Deno.test("répond 400 si email ou displayName est absent du corps", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/create-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ email: "joueur@example.test" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});

Deno.test("répond 400 si aucun Rôle n'est fourni (ni Équipe ni Rôle global) — création atomique, issue #181", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/create-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify(validBody({ playerTeamIds: [], coachTeamIds: [], globalRoles: [] })),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});

Deno.test("répond 400 si globalRoles contient 'admin' (jamais assignable via l'UI, issue #181)", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/create-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify(validBody({ globalRoles: ["admin"] })),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});

Deno.test("transmet playerTeamIds/coachTeamIds/globalRoles à createUser (appel atomique, issue #181)", async () => {
  // Arrange
  const teamId = "10000000-0000-0000-0000-000000000001";
  let receivedRoles: unknown;
  const handle = createHandler({
    isAuthorizedCaller: () => Promise.resolve(true),
    createUser: (_email, _displayName, roles) => {
      receivedRoles = roles;
      return Promise.resolve({ id: "b6e6a0a0-0000-4000-8000-000000000000" });
    },
  });
  const request = new Request("https://example.test/create-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify(validBody({
      playerTeamIds: [teamId],
      coachTeamIds: [],
      globalRoles: ["manager"],
    })),
  });

  // Act
  await handle(request);

  // Assert
  assertEquals(receivedRoles, { playerTeamIds: [teamId], coachTeamIds: [], globalRoles: ["manager"] });
});

Deno.test("répond 403 quand l'appelant n'est ni Admin ni Responsable", async () => {
  // Arrange
  const handle = createHandler({
    isAuthorizedCaller: () => Promise.resolve(false),
    createUser: () => {
      throw new Error("ne devrait pas être appelé");
    },
  });
  const request = new Request("https://example.test/create-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify(validBody()),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 403);
});

Deno.test("répond 200 avec l'id créé quand l'appelant est autorisé", async () => {
  // Arrange
  const handle = createHandler({
    isAuthorizedCaller: () => Promise.resolve(true),
    createUser: () => Promise.resolve({ id: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });
  const request = new Request("https://example.test/create-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify(validBody()),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals(body.id, "b6e6a0a0-0000-4000-8000-000000000000");
});

Deno.test("répond 400 quand createUser échoue (ex. email déjà existant)", async () => {
  // Arrange
  const handle = createHandler({
    isAuthorizedCaller: () => Promise.resolve(true),
    createUser: () => Promise.resolve({ error: "email déjà utilisé" }),
  });
  const request = new Request("https://example.test/create-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify(validBody()),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});
