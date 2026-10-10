// Alias de saisie de la Connexion : taper « admin » ou « entr » à la place de l'email du compte.
// Les emails viennent d'un secret serveur (`LOGIN_ALIASES`) et ne doivent jamais atteindre le navigateur.
export type LoginAliases = Record<string, string>;

export function createAliasResolver(aliases: LoginAliases) {
  const emailByAlias = new Map(Object.entries(aliases).map(([alias, email]) => [alias.trim().toLowerCase(), email]));
  return function resolveAlias(identifier: string): string | null {
    return emailByAlias.get(identifier.trim().toLowerCase()) ?? null;
  };
}

// `LOGIN_ALIASES` est un objet JSON `{"alias": "email"}`.
// `ADMIN_LOGIN_EMAIL` (ancien secret) reste lu pour l'alias « admin », sauf s'il est redéfini dans `LOGIN_ALIASES`.
export function parseLoginAliases(aliasesJson: string | undefined, adminEmail: string | undefined): LoginAliases {
  const aliases: LoginAliases = adminEmail ? { admin: adminEmail } : {};
  if (!aliasesJson) {
    return aliases;
  }
  try {
    const parsed = JSON.parse(aliasesJson);
    for (const [alias, email] of Object.entries(parsed)) {
      if (typeof email === "string" && email !== "") {
        aliases[alias.trim().toLowerCase()] = email;
      }
    }
  } catch {
    // Secret illisible : on garde les alias déjà connus plutôt que de bloquer toute Connexion.
    console.error("LOGIN_ALIASES n'est pas un JSON valide, ignoré");
  }
  return aliases;
}
