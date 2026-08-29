import { assertEquals } from "jsr:@std/assert@1";
import { createHandler } from "./handler.ts";

// Deps factices : aucun des deux appels externes n'est censé être atteint
// par une requête de préflight CORS.
function unusedDeps() {
  return {
    isAuthorizedCaller: () => {
      throw new Error("ne devrait pas être appelé");
    },
    deleteUser: () => {
      throw new Error("ne devrait pas être appelé");
    },
  };
}

Deno.test("répond 204 à une requête de préflight CORS (OPTIONS)", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/delete-user", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/delete-user", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 401 si l'en-tête Authorization est absent", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/delete-user", {
    method: "POST",
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 401);
});

Deno.test("répond 400 si userId est absent du corps", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/delete-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({}),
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
    deleteUser: () => {
      throw new Error("ne devrait pas être appelé");
    },
  });
  const request = new Request("https://example.test/delete-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 403);
});

Deno.test("répond 200 quand l'appelant est autorisé", async () => {
  // Arrange
  let received: string | undefined;
  const handle = createHandler({
    isAuthorizedCaller: () => Promise.resolve(true),
    deleteUser: (userId) => {
      received = userId;
      return Promise.resolve({ ok: true });
    },
  });
  const request = new Request("https://example.test/delete-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 200);
  assertEquals(received, "b6e6a0a0-0000-4000-8000-000000000000");
});

Deno.test("répond 400 quand deleteUser échoue", async () => {
  // Arrange
  const handle = createHandler({
    isAuthorizedCaller: () => Promise.resolve(true),
    deleteUser: () => Promise.resolve({ error: "échec côté Supabase Auth" }),
  });
  const request = new Request("https://example.test/delete-user", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});
