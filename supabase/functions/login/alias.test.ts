import { assertEquals } from "jsr:@std/assert@1";
import { createAliasResolver, parseLoginAliases } from "./alias.ts";

Deno.test("résout un alias en email du compte, sans tenir compte de la casse ni des espaces", () => {
  // Arrange
  const resolve = createAliasResolver({ admin: "compte-reel@example.test" });

  // Act
  const resolved = resolve("  Admin ");

  // Assert
  assertEquals(resolved, "compte-reel@example.test");
});

Deno.test("résout chacun des alias configurés vers son propre email", () => {
  // Arrange
  const resolve = createAliasResolver({ admin: "admin@example.test", entr: "entr@example.test" });

  // Act
  const resolved = resolve("entr");

  // Assert
  assertEquals(resolved, "entr@example.test");
});

Deno.test("ne résout pas un identifiant qui n'est pas un alias", () => {
  // Arrange
  const resolve = createAliasResolver({ admin: "compte-reel@example.test" });

  // Act
  const resolved = resolve("joueur@example.test");

  // Assert
  assertEquals(resolved, null);
});

Deno.test("ne résout rien si aucun alias n'est configuré (secrets absents)", () => {
  // Arrange
  const resolve = createAliasResolver(parseLoginAliases(undefined, undefined));

  // Act
  const resolved = resolve("admin");

  // Assert
  assertEquals(resolved, null);
});

Deno.test("lit les alias du secret LOGIN_ALIASES", () => {
  // Arrange
  const json = '{"admin": "admin@example.test", "Entr": "entr@example.test"}';

  // Act
  const aliases = parseLoginAliases(json, undefined);

  // Assert
  assertEquals(aliases, { admin: "admin@example.test", entr: "entr@example.test" });
});

Deno.test("garde l'ancien secret ADMIN_LOGIN_EMAIL pour l'alias admin quand LOGIN_ALIASES ne le définit pas", () => {
  // Arrange
  const json = '{"entr": "entr@example.test"}';

  // Act
  const aliases = parseLoginAliases(json, "admin@example.test");

  // Assert
  assertEquals(aliases, { admin: "admin@example.test", entr: "entr@example.test" });
});

Deno.test("LOGIN_ALIASES l'emporte sur ADMIN_LOGIN_EMAIL pour l'alias admin", () => {
  // Arrange
  const json = '{"admin": "nouveau@example.test"}';

  // Act
  const aliases = parseLoginAliases(json, "ancien@example.test");

  // Assert
  assertEquals(aliases, { admin: "nouveau@example.test" });
});

Deno.test("ignore un LOGIN_ALIASES illisible sans perdre l'ancien alias admin", () => {
  // Arrange
  const json = "pas du json";

  // Act
  const aliases = parseLoginAliases(json, "admin@example.test");

  // Assert
  assertEquals(aliases, { admin: "admin@example.test" });
});
