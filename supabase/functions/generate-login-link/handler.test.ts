import { assertEquals } from "jsr:@std/assert@1";
import { createHandler } from "./handler.ts";

// Dep factice : ne doit pas être atteinte par une requête de préflight CORS
// ou une méthode/un corps invalide.
function unusedDeps() {
  return {
    generateLoginToken: () => {
      throw new Error("ne devrait pas être appelé");
    },
  };
}

Deno.test("répond 204 à une requête de préflight CORS (OPTIONS)", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/generate-login-link", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/generate-login-link", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 400 si email est absent du corps", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/generate-login-link", {
    method: "POST",
    body: JSON.stringify({}),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});

Deno.test("répond 200 avec le hashed_token quand le lien est généré", async () => {
  // Arrange
  const handle = createHandler({
    generateLoginToken: (email) => Promise.resolve({ hashed_token: `token-pour-${email}` }),
  });
  const request = new Request("https://example.test/generate-login-link", {
    method: "POST",
    body: JSON.stringify({ email: "joueur@example.test" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals(body.hashed_token, "token-pour-joueur@example.test");
});

Deno.test("répond 400 avec unknown_email quand l'email n'existe pas dans Supabase Auth", async () => {
  // Arrange : c'est le cas `type: "recovery"` + `user_not_found` côté GoTrue —
  // jamais de création de compte, contrairement à l'ancien `type: "magiclink"` (issue #53 bis).
  const handle = createHandler({
    generateLoginToken: () => Promise.resolve({ error: "User with this email not found", unknown_email: true }),
  });
  const request = new Request("https://example.test/generate-login-link", {
    method: "POST",
    body: JSON.stringify({ email: "inconnu@example.test" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals([response.status, body.unknown_email], [400, true]);
});

Deno.test("répond 400 sans unknown_email pour une erreur technique (pas un email inconnu)", async () => {
  // Arrange
  const handle = createHandler({
    generateLoginToken: () => Promise.resolve({ error: "échec côté Supabase Auth", unknown_email: false }),
  });
  const request = new Request("https://example.test/generate-login-link", {
    method: "POST",
    body: JSON.stringify({ email: "joueur@example.test" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals([response.status, body.unknown_email], [400, false]);
});

Deno.test("transmet redirectTo à generateLoginToken, pour rediriger vers l'app plutôt que le Site URL par défaut du projet", async () => {
  // Arrange
  let receivedRedirectTo: string | undefined;
  const handle = createHandler({
    generateLoginToken: (_email, redirectTo) => {
      receivedRedirectTo = redirectTo;
      return Promise.resolve({ hashed_token: "peu-importe" });
    },
  });
  const request = new Request("https://example.test/generate-login-link", {
    method: "POST",
    body: JSON.stringify({ email: "joueur@example.test", redirectTo: "https://app.example.test/" }),
  });

  // Act
  await handle(request);

  // Assert
  assertEquals(receivedRedirectTo, "https://app.example.test/");
});
