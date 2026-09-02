-- Programmation du rappel automatique aux non-répondants (issue #102) : pg_cron appelle
-- l'Edge Function send-reminders via pg_net, toutes les heures, 24h/24 — la fenêtre 8h-22h
-- Europe/Paris de la spec est vérifiée côté Function (isWithinSendingHours), pas ici : une
-- expression cron tourne en UTC et gérerait mal le changement heure d'été/hiver.
--
-- Prérequis manuels (jamais commis dans le repo, posés dans Vault Supabase — dashboard ou
-- `select vault.create_secret(valeur, nom)`) :
--   - secret nommé 'send_reminders_url' : "<url-projet>/functions/v1/send-reminders"
--   - secret nommé 'cron_secret' : même valeur que CRON_SECRET posé sur la Function elle-même
create extension if not exists pg_cron with schema extensions;
create extension if not exists pg_net with schema extensions;

select cron.schedule(
  'send-reminders-hourly',
  '0 * * * *',
  $$
  select net.http_post(
    url := (select decrypted_secret from vault.decrypted_secrets where name = 'send_reminders_url'),
    headers := jsonb_build_object(
      'Content-Type', 'application/json',
      'Authorization', 'Bearer ' || (select decrypted_secret from vault.decrypted_secrets where name = 'cron_secret')
    )
  );
  $$
);

-- Purge périodique (rétention 7 jours) pour ne pas gonfler le stockage Free (issue #102).
select cron.schedule(
  'purge-cron-job-run-details',
  '0 3 * * *',
  $$delete from cron.job_run_details where end_time < now() - interval '7 days';$$
);
