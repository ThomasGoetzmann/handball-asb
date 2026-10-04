import { assertEquals } from "jsr:@std/assert@1";
import { createAliasResolver } from "./alias.ts";

Deno.test("résout « admin » en email du compte, sans tenir compte de la casse ni des espaces", () => {
  // Arrange
  const resolve = createAliasResolver("compte-reel@example.test");

  // Act
  const resolved = resolve("  Admin ");

  // Assert
  assertEquals(resolved, "compte-reel@example.test");
});

Deno.test("ne résout pas un identifiant qui n'est pas l'alias", () => {
  // Arrange
  const resolve = createAliasResolver("compte-reel@example.test");

  // Act
  const resolved = resolve("joueur@example.test");

  // Assert
  assertEquals(resolved, null);
});

Deno.test("ne résout rien si l'email de l'alias n'est pas configuré (secret absent)", () => {
  // Arrange
  const resolve = createAliasResolver(undefined);

  // Act
  const resolved = resolve("admin");

  // Assert
  assertEquals(resolved, null);
});
