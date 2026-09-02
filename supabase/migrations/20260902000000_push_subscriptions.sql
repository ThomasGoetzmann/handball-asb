-- Abonnement Web Push d'un Utilisateur (opt-in Joueur, issue #101).
-- endpoint unique (pas user_id+endpoint) : l'endpoint identifie déjà un couple
-- navigateur/appareil précis côté service de push, un même Utilisateur peut en avoir
-- plusieurs (plusieurs appareils) mais jamais deux fois le même — l'upsert applicatif
-- se fait donc `on conflict (endpoint)`, pour mettre à jour plutôt que dupliquer.
create table public.push_subscriptions (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public."user" (id) on delete cascade,
  endpoint text not null unique,
  p256dh text not null,
  auth text not null,
  created_at timestamptz not null default now()
);

create index on public.push_subscriptions (user_id);

alter table public.push_subscriptions enable row level security;

-- Chacun ne gère que ses propres abonnements (spec issue #101).
create policy "push_subscriptions_select_self" on public.push_subscriptions
  for select to authenticated
  using (user_id = auth.uid());

create policy "push_subscriptions_insert_self" on public.push_subscriptions
  for insert to authenticated
  with check (user_id = auth.uid());

create policy "push_subscriptions_update_self" on public.push_subscriptions
  for update to authenticated
  using (user_id = auth.uid())
  with check (user_id = auth.uid());

create policy "push_subscriptions_delete_self" on public.push_subscriptions
  for delete to authenticated
  using (user_id = auth.uid());
