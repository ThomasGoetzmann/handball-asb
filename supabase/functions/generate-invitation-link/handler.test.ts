import { assertEquals } from "jsr:@std/assert@1";
import { createHandler } from "./handler.ts";

// Deps factices : aucun des deux appels externes n'est censé être atteint
// par une requête de préflight CORS.
function unusedDeps() {
  return {
    readInvitationEmail: () => {
      throw new Error("ne devrait pas être appelé");
    },
    generateMagicLink: () => {
      throw new Error("ne devrait pas être appelé");
    },
  };
}

Deno.test("répond 204 à une requête de préflight CORS (OPTIONS)", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/generate-invitation-link", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/generate-invitation-link", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 401 si l'en-tête Authorization est absent", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/generate-invitation-link", {
    method: "POST",
    body: JSON.stringify({ invitationId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 401);
});

Deno.test("répond 400 si invitationId est absent du corps", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/generate-invitation-link", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({}),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});

Deno.test("répond 200 avec l'action_link quand l'invitation est lisible et le lien généré", async () => {
  // Arrange
  const handle = createHandler({
    readInvitationEmail: () => Promise.resolve({ email: "joueur@example.test" }),
    generateMagicLink: (email) =>
      Promise.resolve({ action_link: `https://auth.example.test/verify?email=${email}` }),
  });
  const request = new Request("https://example.test/generate-invitation-link", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ invitationId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals(body.action_link, "https://auth.example.test/verify?email=joueur@example.test");
});

Deno.test("répond 400 quand generateMagicLink échoue", async () => {
  // Arrange
  const handle = createHandler({
    readInvitationEmail: () => Promise.resolve({ email: "joueur@example.test" }),
    generateMagicLink: () => Promise.resolve({ error: "échec côté Supabase Auth" }),
  });
  const request = new Request("https://example.test/generate-invitation-link", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ invitationId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});

Deno.test("transmet redirectTo à generateMagicLink, pour rediriger vers l'app plutôt que le Site URL par défaut du projet", async () => {
  // Arrange
  let receivedRedirectTo: string | undefined;
  const handle = createHandler({
    readInvitationEmail: () => Promise.resolve({ email: "joueur@example.test" }),
    generateMagicLink: (_email, redirectTo) => {
      receivedRedirectTo = redirectTo;
      return Promise.resolve({ action_link: "https://auth.example.test/verify" });
    },
  });
  const request = new Request("https://example.test/generate-invitation-link", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({
      invitationId: "b6e6a0a0-0000-4000-8000-000000000000",
      redirectTo: "https://app.example.test/",
    }),
  });

  // Act
  await handle(request);

  // Assert
  assertEquals(receivedRedirectTo, "https://app.example.test/");
});

Deno.test("répond 403 quand l'invitation n'est pas lisible par l'appelant (RLS)", async () => {
  // Arrange
  const handle = createHandler({
    readInvitationEmail: () => Promise.resolve(null),
    generateMagicLink: () => {
      throw new Error("ne devrait pas être appelé");
    },
  });
  const request = new Request("https://example.test/generate-invitation-link", {
    method: "POST",
    headers: { Authorization: "Bearer un-jwt" },
    body: JSON.stringify({ invitationId: "b6e6a0a0-0000-4000-8000-000000000000" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 403);
});
