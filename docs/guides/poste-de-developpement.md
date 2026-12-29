# Configurer son poste de développement

## 1. Installer les outils

| Outil | Rôle | Installation |
|---|---|---|
| Git | Sources | [git-scm.com](https://git-scm.com/downloads) |
| SDK .NET 11 | Application, scraper, scripts | [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/11.0) |
| Docker ou Podman | Conteneurs de la stack Supabase | [Docker](https://docs.docker.com/get-started/get-docker/), [Podman](https://podman.io/docs/installation) |
| Supabase CLI | Base et Edge Functions locales | [guide officiel](https://supabase.com/docs/guides/local-development/cli/getting-started) |
| Deno 2 | Edge Functions et leurs tests | [docs.deno.com](https://docs.deno.com/runtime/getting_started/installation/) |
| `bash`, `curl` | `scripts/rundev.sh` | fournis par Linux et macOS ; sous Windows, passer par WSL |

Facultatifs :

- [gitleaks](https://github.com/gitleaks/gitleaks) : requis par le hook de fin de tâche de Claude Code.
- `jq` : requis par le hook de protection de la production et par `tests/scripts/send-test-reminder.sh`.
- [GitHub CLI](https://cli.github.com/) : issues et pull requests.

## 2. Préparer .NET

```bash
dotnet workload install wasm-tools
dotnet dev-certs https --trust
```

Sous Linux, `--trust` peut ne faire confiance au certificat que partiellement. L'app reste utilisable en HTTP sur le port 5145.

Avec un SDK installé dans `~/.dotnet`, définir `DOTNET_ROOT` sur ce dossier. Avec [mise](https://mise.jdx.dev/), `mise.local.toml` le fait déjà.

## 3. Préparer les conteneurs

Docker : démarrer le service, et vérifier que `docker ps` répond sans `sudo`.

Podman sous Linux : la Supabase CLI a besoin du socket de l'API.

```bash
systemctl --user enable --now podman.socket
export DOCKER_HOST="unix://$XDG_RUNTIME_DIR/podman/podman.sock"
```

Avec fish :

```fish
systemctl --user enable --now podman.socket
set -Ux DOCKER_HOST unix://$XDG_RUNTIME_DIR/podman/podman.sock
```

## 4. Récupérer le code et lancer

```bash
git clone https://github.com/ThomasGoetzmann/handball-asb.git
cd handball-asb
./scripts/rundev.sh
```

Le premier lancement télécharge les images Supabase, il est donc nettement plus long que les suivants. Le script :

1. génère des clés VAPID locales dans `supabase/functions/.env` (ignoré par git) ;
2. démarre la stack Supabase, avec les migrations et le seed au premier démarrage ;
3. sert les Edge Functions ;
4. compile et lance l'app.

## 5. Vérifier

- L'app répond sur http://localhost:5145.
- La connexion avec `joueur01.local@yopmail.com`, sans mot de passe, affiche les entraînements.
- Supabase Studio répond sur http://127.0.0.1:54323.

`Ctrl+C` arrête l'app et les Edge Functions. La stack Supabase reste démarrée ; `supabase stop` l'arrête.

Aucun accès à la production n'est nécessaire pour développer.

## En cas de problème

| Symptôme | Piste |
|---|---|
| `Cannot connect to the Docker daemon` | Démarrer Docker, ou vérifier `DOCKER_HOST` (étape 3). |
| Port 543xx déjà utilisé | Un autre projet Supabase tourne : `supabase stop --project-id <nom>`. |
| « Les Edge Functions ne répondent pas » | Lancer `supabase functions serve --env-file supabase/functions/.env` pour voir l'erreur. |
| Connexion en échec (503) | Les Edge Functions ne sont pas servies : relancer `./scripts/rundev.sh`. |
| Aucun match à venir | Les matchs de démo sont datés du dernier chargement : `supabase db reset` (efface la base locale). |
