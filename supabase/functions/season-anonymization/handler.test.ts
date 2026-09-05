import { assertEquals } from "jsr:@std/assert@1";
import { createHandler } from "./handler.ts";

// Deps factices : aucun des deux appels externes n'est censé être atteint
// par une requête de préflight CORS.
function unusedDeps() {
  return {
    getAdminCallerId: () => {
      throw new Error("ne devrait pas être appelé");
    },
    anonymizeSeason: () => {
      throw new Error("ne devrait pas être appelé");
    },
  };
}

Deno.test("répond 204 à une requête de préflight CORS (OPTIONS)", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/season-anonymization", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/season-anonymization", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 401 si l'en-tête Authorization est absent", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/season-anonymization", {
    method: "POST",
    body: JSON.stringify({ seasonStartDate: "2024-07-01" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 401);
});

Deno.test("répond 400 si seasonStartDate est absent du corps", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/season-anonymization", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({}),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});

Deno.test("répond 403 quand l'appelant n'est pas Admin", async () => {
  // Arrange
  const handle = createHandler({
    getAdminCallerId: () => Promise.resolve(undefined),
    anonymizeSeason: () => {
      throw new Error("ne devrait pas être appelé");
    },
  });
  const request = new Request("https://example.test/season-anonymization", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ seasonStartDate: "2024-07-01" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 403);
});

Deno.test("répond 200 avec le nombre de Réponses anonymisées quand l'appelant est Admin", async () => {
  // Arrange
  const adminId = "b6e6a0a0-0000-4000-8000-000000000000";
  let received: { seasonStartDate: string; performedBy: string } | undefined;
  const handle = createHandler({
    getAdminCallerId: () => Promise.resolve(adminId),
    anonymizeSeason: (seasonStartDate, performedBy) => {
      received = { seasonStartDate, performedBy };
      return Promise.resolve({ anonymizedCount: 3 });
    },
  });
  const request = new Request("https://example.test/season-anonymization", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ seasonStartDate: "2024-07-01" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals(response.status, 200);
  assertEquals(body, { ok: true, anonymizedCount: 3 });
  assertEquals(received, { seasonStartDate: "2024-07-01", performedBy: adminId });
});

Deno.test("répond 400 quand anonymizeSeason échoue (ex. Saison pas encore écoulée)", async () => {
  // Arrange
  const handle = createHandler({
    getAdminCallerId: () => Promise.resolve("b6e6a0a0-0000-4000-8000-000000000000"),
    anonymizeSeason: () => Promise.resolve({ error: "La saison n'est pas encore entièrement écoulée." }),
  });
  const request = new Request("https://example.test/season-anonymization", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ seasonStartDate: "2026-07-01" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});
