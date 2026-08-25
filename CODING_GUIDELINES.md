# Coding guidelines

## Commentaires

### Retour à la ligne

- Ne pas retourner à la ligne selon un nombre de caractères fixe.
- Retourner à la ligne après une ponctuation naturelle : `.`, `,`, `:`, `;`, `!`, `?` — là où une personne ferait une pause en lisant à voix haute.
- Le commentaire doit se lire comme une phrase normale, pas comme un bloc justifié.

Exemple :

```csharp
// Mauvais (coupure arbitraire, pas de lien avec la
// ponctuation ou le sens)
// Vérifie que l'utilisateur est bien membre de l'équipe avant
// d'autoriser l'accès à la feuille de présence

// Bon (coupure après une ponctuation naturelle)
// Vérifie que l'utilisateur est membre de l'équipe,
// avant d'autoriser l'accès à la feuille de présence.
```

### Concision

- Toujours écrire le commentaire le plus court et le plus simple possible.
- Une idée par phrase, pas de sur-explication.
- Si le code est déjà clair par lui-même, ne pas commenter.
