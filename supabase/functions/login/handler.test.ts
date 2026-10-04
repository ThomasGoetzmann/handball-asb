import { assertEquals } from "jsr:@std/assert@1";
import { createHandler as createRealHandler, type LoginLinkDeps } from "./handler.ts";

// Les nouvelles dépendances (alias, mot de passe) ont par défaut une valeur neutre : aucun alias,
// aucun compte avec mot de passe — le comportement « email seul » d'origine.
function createHandler(deps: Pick<LoginLinkDeps, "generateLoginToken"> & Partial<LoginLinkDeps>) {
  return createRealHandler({
    resolveAlias: () => null,
    hasPassword: () => Promise.resolve(false),
    verifyPassword: () => Promise.resolve(false),
    ...deps,
  });
}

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
  const request = new Request("https://example.test/login", { method: "OPTIONS" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 204);
});

Deno.test("répond 405 à une méthode autre que POST", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/login", { method: "GET" });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 405);
});

Deno.test("répond 400 si email est absent du corps", async () => {
  // Arrange
  const handle = createHandler(unusedDeps());
  const request = new Request("https://example.test/login", {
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
  const request = new Request("https://example.test/login", {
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
  const request = new Request("https://example.test/login", {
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
  const request = new Request("https://example.test/login", {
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
  const request = new Request("https://example.test/login", {
    method: "POST",
    body: JSON.stringify({ email: "joueur@example.test", redirectTo: "https://app.example.test/" }),
  });

  // Act
  await handle(request);

  // Assert
  assertEquals(receivedRedirectTo, "https://app.example.test/");
});

Deno.test("répond 400 password_required quand le compte a un mot de passe et que seul l'email est fourni", async () => {
  // Arrange
  const handle = createHandler({
    generateLoginToken: () => {
      throw new Error("ne devrait pas être appelé");
    },
    hasPassword: () => Promise.resolve(true),
  });
  const request = new Request("https://example.test/login", {
    method: "POST",
    body: JSON.stringify({ email: "protege@example.test" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals([response.status, body.password_required], [400, true]);
});

Deno.test("répond 200 avec le hashed_token quand le mot de passe est correct", async () => {
  // Arrange
  const handle = createHandler({
    generateLoginToken: (email) => Promise.resolve({ hashed_token: `token-pour-${email}` }),
    hasPassword: () => Promise.resolve(true),
    verifyPassword: (_email, password) => Promise.resolve(password === "bon-mot-de-passe"),
  });
  const request = new Request("https://example.test/login", {
    method: "POST",
    body: JSON.stringify({ email: "protege@example.test", password: "bon-mot-de-passe" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals([response.status, body.hashed_token], [200, "token-pour-protege@example.test"]);
});

Deno.test("répond 401 avec un message générique quand le mot de passe est incorrect", async () => {
  // Arrange
  const handle = createHandler({
    generateLoginToken: () => {
      throw new Error("ne devrait pas être appelé");
    },
    hasPassword: () => Promise.resolve(true),
    verifyPassword: () => Promise.resolve(false),
  });
  const request = new Request("https://example.test/login", {
    method: "POST",
    body: JSON.stringify({ email: "protege@example.test", password: "mauvais" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals([response.status, body.error], [401, "Identifiant ou mot de passe incorrect"]);
});

Deno.test("résout l'alias côté serveur et ne renvoie jamais l'email résolu", async () => {
  // Arrange
  const resolvedEmail = "compte-reel@example.test";
  let tokenEmail: string | undefined;
  const handle = createHandler({
    resolveAlias: (identifier) => (identifier === "admin" ? resolvedEmail : null),
    generateLoginToken: (email) => {
      tokenEmail = email;
      return Promise.resolve({ hashed_token: "jeton" });
    },
    hasPassword: () => Promise.resolve(true),
    verifyPassword: () => Promise.resolve(true),
  });
  const request = new Request("https://example.test/login", {
    method: "POST",
    body: JSON.stringify({ email: "admin", password: "bon-mot-de-passe" }),
  });

  // Act
  const response = await handle(request);
  const responseText = await response.text();

  // Assert
  assertEquals([tokenEmail, responseText.includes(resolvedEmail)], [resolvedEmail, false]);
});

Deno.test("refuse l'alias avec 400 si le compte n'a pas de mot de passe, même sans mot de passe fourni", async () => {
  // Arrange
  const handle = createHandler({
    resolveAlias: () => "compte-reel@example.test",
    generateLoginToken: () => {
      throw new Error("ne devrait pas être appelé");
    },
    hasPassword: () => Promise.resolve(false),
  });
  const request = new Request("https://example.test/login", {
    method: "POST",
    body: JSON.stringify({ email: "admin" }),
  });

  // Act
  const response = await handle(request);
  const body = await response.json();

  // Assert
  assertEquals([response.status, body.error], [400, "Compte non configuré : mot de passe manquant"]);
});

Deno.test("refuse l'alias avec 400 si le compte n'a pas de mot de passe, même avec un mot de passe fourni", async () => {
  // Arrange
  const handle = createHandler({
    resolveAlias: () => "compte-reel@example.test",
    generateLoginToken: () => {
      throw new Error("ne devrait pas être appelé");
    },
    hasPassword: () => Promise.resolve(false),
    verifyPassword: () => Promise.resolve(true),
  });
  const request = new Request("https://example.test/login", {
    method: "POST",
    body: JSON.stringify({ email: "admin", password: "peu-importe" }),
  });

  // Act
  const response = await handle(request);

  // Assert
  assertEquals(response.status, 400);
});
