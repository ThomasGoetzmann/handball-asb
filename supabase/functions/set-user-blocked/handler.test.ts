import { assertEquals } from "jsr:@std/assert@1";
import { createHandler } from "./handler.ts";

// Deps factices : aucun des deux appels externes n'est censé être atteint
// par une requête de préflight CORS.
function unusedDeps() {
  return {
    isAdminCaller: () => {
      throw new Error("ne devrait pas être appelé");
    },
    setUserBlocked: () => {
      throw new Error("ne devrait pas être appelé");
    },
  };
}

Deno.test("répond 204 à une requête de préflight CORS (OPTIONS)", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/set-user-blocked", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/set-user-blocked", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 401 si l'en-tête Authorization est absent", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/set-user-blocked", {
    method: "POST",
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000", blocked: true }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 401);
});

Deno.test("répond 400 si userId ou blocked est absent du corps", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/set-user-blocked", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});

Deno.test("répond 403 quand l'appelant n'est pas Admin", async () => {
  // Arrange
  const handle = createHandler({
    isAdminCaller: () => Promise.resolve(false),
    setUserBlocked: () => {
      throw new Error("ne devrait pas être appelé");
    },
  });
  const request = new Request("https://example.test/set-user-blocked", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000", blocked: true }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 403);
});

Deno.test("répond 200 quand l'appelant est Admin", async () => {
  // Arrange
  let received: { userId: string; blocked: boolean } | undefined;
  const handle = createHandler({
    isAdminCaller: () => Promise.resolve(true),
    setUserBlocked: (userId, blocked) => {
      received = { userId, blocked };
      return Promise.resolve({ ok: true });
    },
  });
  const request = new Request("https://example.test/set-user-blocked", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000", blocked: true }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 200);
  assertEquals(received, { userId: "b6e6a0a0-0000-4000-8000-000000000000", blocked: true });
});

Deno.test("répond 400 quand setUserBlocked échoue", async () => {
  // Arrange
  const handle = createHandler({
    isAdminCaller: () => Promise.resolve(true),
    setUserBlocked: () => Promise.resolve({ error: "échec côté Supabase Auth" }),
  });
  const request = new Request("https://example.test/set-user-blocked", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ userId: "b6e6a0a0-0000-4000-8000-000000000000", blocked: false }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});
