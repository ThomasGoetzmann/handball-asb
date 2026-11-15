-- Advisors 8 et 9 (docs/supabase-advisors.md) : mêmes décisions d'accès, policies réécrites.
-- Point 8 : une seule policy permissive par table et par action, condition = OR des anciennes.
-- Point 9 : auth.uid() devient (select auth.uid()), évalué une fois par requête et non par ligne.

-- ── Point 8 : fusions ──────────────────────────────────────────────────

-- `true OR …` vaut `true` : la policy *_select_member n'apportait plus rien depuis l'écran Calendrier.
drop policy "competition_select_member" on public.competition;
drop policy "match_select_member" on public.match;
drop policy "team_select_member" on public.team;

-- recurring_slot_write_coach (for all) recouvrait la lecture :
-- l'écriture est éclatée par action, la lecture fusionnée avec recurring_slot_select_member.
drop policy "recurring_slot_select_member" on public.recurring_slot;
drop policy "recurring_slot_write_coach" on public.recurring_slot;

create policy "recurring_slot_select_member" on public.recurring_slot
  for select to authenticated
  using (
    public.has_active_membership(team_id)
    or public.has_permission((select auth.uid()), 'voir_statistiques', team_id)
    or public.has_permission((select auth.uid()), 'gerer_rdv', team_id)
  );

create policy "recurring_slot_insert_coach" on public.recurring_slot
  for insert to authenticated
  with check (public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

create policy "recurring_slot_update_coach" on public.recurring_slot
  for update to authenticated
  using (public.has_permission((select auth.uid()), 'gerer_rdv', team_id))
  with check (public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

create policy "recurring_slot_delete_coach" on public.recurring_slot
  for delete to authenticated
  using (public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

-- training_insert_coach_cancel devient la troisième branche de training_insert_member_or_coach.
drop policy "training_insert_coach_cancel" on public.training;
drop policy "training_insert_member_or_coach" on public.training;

create policy "training_insert_member_or_coach" on public.training
  for insert to authenticated
  with check (
    (source = 'manual' and public.has_permission((select auth.uid()), 'gerer_rdv', team_id))
    or (source = 'auto_slot' and public.has_permission((select auth.uid()), 'renseigner_presence', team_id))
    or (source = 'auto_slot' and cancelled = true and public.has_permission((select auth.uid()), 'gerer_rdv', team_id))
  );

-- ── Point 9 : (select auth.uid()) ──────────────────────────────────────

-- match
drop policy "match_insert_coach" on public.match;
create policy "match_insert_coach" on public.match
  for insert to authenticated
  with check (source = 'manual' and public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

drop policy "match_update_coach" on public.match;
create policy "match_update_coach" on public.match
  for update to authenticated
  using (public.has_permission((select auth.uid()), 'gerer_rdv', team_id))
  with check (public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

drop policy "match_delete_coach_manual" on public.match;
create policy "match_delete_coach_manual" on public.match
  for delete to authenticated
  using (source = 'manual' and public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

-- match_selection
drop policy "match_selection_select_member" on public.match_selection;
create policy "match_selection_select_member" on public.match_selection
  for select to authenticated
  using (
    public.has_active_membership(public.response_match_team_id(response_id))
    or public.has_permission((select auth.uid()), 'voir_statistiques', public.response_match_team_id(response_id))
  );

drop policy "match_selection_insert_coach" on public.match_selection;
create policy "match_selection_insert_coach" on public.match_selection
  for insert to authenticated
  with check (
    exists (select 1 from public.response r where r.id = match_selection.response_id and r.value = 'present')
    and public.has_permission((select auth.uid()), 'gerer_selection_match', public.response_match_team_id(response_id))
  );

drop policy "match_selection_delete_coach_or_self" on public.match_selection;
create policy "match_selection_delete_coach_or_self" on public.match_selection
  for delete to authenticated
  using (
    exists (select 1 from public.response r where r.id = match_selection.response_id and r.user_id = (select auth.uid()))
    or public.has_permission((select auth.uid()), 'gerer_selection_match', public.response_match_team_id(response_id))
  );

-- membership
drop policy "membership_select_member" on public.membership;
create policy "membership_select_member" on public.membership
  for select to authenticated
  using (
    public.has_active_membership(team_id)
    or public.has_permission((select auth.uid()), 'voir_statistiques', team_id)
  );

drop policy "membership_insert_coach" on public.membership;
create policy "membership_insert_coach" on public.membership
  for insert to authenticated
  with check (public.has_permission((select auth.uid()), 'gerer_adhesions', team_id));

drop policy "membership_update_coach" on public.membership;
create policy "membership_update_coach" on public.membership
  for update to authenticated
  using (public.has_permission((select auth.uid()), 'gerer_adhesions', team_id))
  with check (public.has_permission((select auth.uid()), 'gerer_adhesions', team_id));

-- push_subscriptions
drop policy "push_subscriptions_select_self" on public.push_subscriptions;
create policy "push_subscriptions_select_self" on public.push_subscriptions
  for select to authenticated
  using (user_id = (select auth.uid()));

drop policy "push_subscriptions_insert_self" on public.push_subscriptions;
create policy "push_subscriptions_insert_self" on public.push_subscriptions
  for insert to authenticated
  with check (user_id = (select auth.uid()));

drop policy "push_subscriptions_update_self" on public.push_subscriptions;
create policy "push_subscriptions_update_self" on public.push_subscriptions
  for update to authenticated
  using (user_id = (select auth.uid()))
  with check (user_id = (select auth.uid()));

drop policy "push_subscriptions_delete_self" on public.push_subscriptions;
create policy "push_subscriptions_delete_self" on public.push_subscriptions
  for delete to authenticated
  using (user_id = (select auth.uid()));

-- response
drop policy "response_select_member" on public.response;
create policy "response_select_member" on public.response
  for select to authenticated
  using (
    public.has_active_membership(public.rdv_team_id(training_id, match_id))
    or public.has_permission((select auth.uid()), 'voir_statistiques', public.rdv_team_id(training_id, match_id))
  );

drop policy "response_insert_self_or_coach" on public.response;
create policy "response_insert_self_or_coach" on public.response
  for insert to authenticated
  with check (
    (
      user_id = (select auth.uid())
      and entered_by_user_id is null
      and public.has_permission((select auth.uid()), 'renseigner_presence', public.rdv_team_id(training_id, match_id))
      and not public.rdv_finished(training_id, match_id)
    )
    or (
      user_id <> (select auth.uid())
      and entered_by_user_id = (select auth.uid())
      and public.has_permission((select auth.uid()), 'saisir_reponse_tiers', public.rdv_team_id(training_id, match_id))
    )
  );

drop policy "response_update_self_or_coach" on public.response;
create policy "response_update_self_or_coach" on public.response
  for update to authenticated
  using (
    user_id = (select auth.uid())
    or public.has_permission((select auth.uid()), 'saisir_reponse_tiers', public.rdv_team_id(training_id, match_id))
  )
  with check (
    (
      user_id = (select auth.uid())
      and entered_by_user_id is null
      and public.has_permission((select auth.uid()), 'renseigner_presence', public.rdv_team_id(training_id, match_id))
      and not public.rdv_finished(training_id, match_id)
    )
    or (
      user_id <> (select auth.uid())
      and entered_by_user_id = (select auth.uid())
      and public.has_permission((select auth.uid()), 'saisir_reponse_tiers', public.rdv_team_id(training_id, match_id))
    )
  );

drop policy "response_delete_self_or_coach" on public.response;
create policy "response_delete_self_or_coach" on public.response
  for delete to authenticated
  using (
    (user_id = (select auth.uid()) and not public.rdv_finished(training_id, match_id))
    or (
      user_id <> (select auth.uid())
      and public.has_permission((select auth.uid()), 'saisir_reponse_tiers', public.rdv_team_id(training_id, match_id))
    )
  );

-- scraper_run, season_anonymization
drop policy "scraper_run_select_admin" on public.scraper_run;
create policy "scraper_run_select_admin" on public.scraper_run
  for select to authenticated
  using (public.has_permission((select auth.uid()), 'declencher_scraper'));

drop policy "season_anonymization_select_admin" on public.season_anonymization;
create policy "season_anonymization_select_admin" on public.season_anonymization
  for select to authenticated
  using (public.has_permission((select auth.uid()), 'anonymiser_saison'));

-- training
drop policy "training_select_member" on public.training;
create policy "training_select_member" on public.training
  for select to authenticated
  using (
    public.has_active_membership(team_id)
    or public.has_permission((select auth.uid()), 'voir_statistiques', team_id)
  );

drop policy "training_update_coach" on public.training;
create policy "training_update_coach" on public.training
  for update to authenticated
  using (public.has_permission((select auth.uid()), 'gerer_rdv', team_id))
  with check (public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

drop policy "training_delete_coach_manual" on public.training;
create policy "training_delete_coach_manual" on public.training
  for delete to authenticated
  using (source = 'manual' and public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

-- training_cancellation
drop policy "training_cancellation_select_member" on public.training_cancellation;
create policy "training_cancellation_select_member" on public.training_cancellation
  for select to authenticated
  using (
    public.has_active_membership(team_id)
    or public.has_permission((select auth.uid()), 'voir_statistiques', team_id)
  );

drop policy "training_cancellation_insert_coach" on public.training_cancellation;
create policy "training_cancellation_insert_coach" on public.training_cancellation
  for insert to authenticated
  with check (created_by = (select auth.uid()) and public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

drop policy "training_cancellation_update_coach" on public.training_cancellation;
create policy "training_cancellation_update_coach" on public.training_cancellation
  for update to authenticated
  using (public.has_permission((select auth.uid()), 'gerer_rdv', team_id))
  with check (public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

drop policy "training_cancellation_delete_coach" on public.training_cancellation;
create policy "training_cancellation_delete_coach" on public.training_cancellation
  for delete to authenticated
  using (public.has_permission((select auth.uid()), 'gerer_rdv', team_id));

-- user
drop policy "user_insert_self" on public."user";
create policy "user_insert_self" on public."user"
  for insert to authenticated
  with check (id = (select auth.uid()));

drop policy "user_update_self_or_admin" on public."user";
create policy "user_update_self_or_admin" on public."user"
  for update to authenticated
  using (id = (select auth.uid()) or public.has_permission((select auth.uid()), 'gerer_utilisateurs'))
  with check (id = (select auth.uid()) or public.has_permission((select auth.uid()), 'gerer_utilisateurs'));

-- user_role
drop policy "user_role_insert_manager" on public.user_role;
create policy "user_role_insert_manager" on public.user_role
  for insert to authenticated
  with check (
    public.has_permission((select auth.uid()), 'gerer_roles_globaux')
    and role_id in (select id from public.role where name <> 'admin')
  );

drop policy "user_role_delete_manager" on public.user_role;
create policy "user_role_delete_manager" on public.user_role
  for delete to authenticated
  using (
    public.has_permission((select auth.uid()), 'gerer_roles_globaux')
    and role_id in (select id from public.role where name <> 'admin')
  );
