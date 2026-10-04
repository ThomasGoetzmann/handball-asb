// Alias de saisie de la Connexion : taper « admin » à la place de l'email du compte Admin principal.
// L'email vient d'un secret serveur (`ADMIN_LOGIN_EMAIL`) et ne doit jamais atteindre le navigateur.
const ADMIN_ALIAS = "admin";

export function createAliasResolver(adminEmail: string | undefined) {
  return function resolveAlias(identifier: string): string | null {
    if (!adminEmail || identifier.trim().toLowerCase() !== ADMIN_ALIAS) {
      return null;
    }
    return adminEmail;
  };
}
