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

Deno.test("répond 403 quand l'appelant n'est ni Entraîneur actif ni Admin", async () => {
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
    body: JSON.stringify({ email: "joueur@example.test", displayName: "Jojo" }),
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
    body: JSON.stringify({ email: "joueur@example.test", displayName: "Jojo" }),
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
    body: JSON.stringify({ email: "joueur@example.test", displayName: "Jojo" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});
