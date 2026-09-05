import { assertEquals } from "jsr:@std/assert@1";
import { createHandler } from "./handler.ts";

// Deps factices : aucun des deux appels externes n'est censé être atteint
// par une requête de préflight CORS.
function unusedDeps() {
  return {
    isAdminCaller: () => {
      throw new Error("ne devrait pas être appelé");
    },
    dispatchScraperWorkflow: () => {
      throw new Error("ne devrait pas être appelé");
    },
  };
}

Deno.test("répond 204 à une requête de préflight CORS (OPTIONS)", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/trigger-ffhb-scraper", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/trigger-ffhb-scraper", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 401 si l'en-tête Authorization est absent", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/trigger-ffhb-scraper", { method: "POST" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 401);
});

Deno.test("répond 403 quand l'appelant n'est pas Admin", async () => {
  // Arrange
  const handle = createHandler({
    isAdminCaller: () => Promise.resolve(false),
    dispatchScraperWorkflow: () => {
      throw new Error("ne devrait pas être appelé");
    },
  });
  const request = new Request("https://example.test/trigger-ffhb-scraper", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 403);
});

Deno.test("répond 200 quand l'appelant est Admin", async () => {
  // Arrange
  let dispatchCalled = false;
  const handle = createHandler({
    isAdminCaller: () => Promise.resolve(true),
    dispatchScraperWorkflow: () => {
      dispatchCalled = true;
      return Promise.resolve({ ok: true });
    },
  });
  const request = new Request("https://example.test/trigger-ffhb-scraper", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals([response.status, dispatchCalled, body], [200, true, { ok: true }]);
});

Deno.test("répond 400 quand dispatchScraperWorkflow échoue", async () => {
  // Arrange
  const handle = createHandler({
    isAdminCaller: () => Promise.resolve(true),
    dispatchScraperWorkflow: () => Promise.resolve({ error: "échec côté GitHub" }),
  });
  const request = new Request("https://example.test/trigger-ffhb-scraper", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals([response.status, body], [400, { error: "échec côté GitHub" }]);
});
