-- Tables for Outbreak: Three Knocks. Run once in Supabase > SQL editor.
-- Only the game's server touches these. Row level security is on with no policies, so the public key sees nothing.

create table if not exists public.players (
  uid  text primary key,
  rev  integer not null,
  data jsonb   not null
);

create table if not exists public.runs (
  night    integer not null,
  uid      text    not null,
  name     text    not null,
  score    integer not null check (score >= 0),
  hour     integer not null check (hour between 0 and 5),
  survived boolean not null,
  primary key (night, uid)
);
create index if not exists runs_board on public.runs (night, score desc);

create table if not exists public.fallen (
  id       uuid primary key,
  night    integer not null,
  uid      text    not null,
  name     text    not null,
  hour     integer not null,
  words    text    not null,
  cured_by text,
  fell_at  timestamptz not null default now()
);
create index if not exists fallen_tonight on public.fallen (night, fell_at desc);

create table if not exists public.payments (
  id       text primary key,
  uid      text    not null,
  product  text    not null,
  amount   numeric not null,
  status   text    not null,
  txid     text,
  made_at  timestamptz not null default now()
);

alter table public.players  enable row level security;
alter table public.runs     enable row level security;
alter table public.fallen   enable row level security;
alter table public.payments enable row level security;
revoke all on public.players, public.runs, public.fallen, public.payments from anon, authenticated;
grant select, insert, update, delete on public.players, public.runs, public.fallen, public.payments to service_role;

create or replace function public.keep_best_run(p_uid text, p_night integer, p_name text, p_score integer, p_hour integer, p_survived boolean)
returns void language sql set search_path = '' as $$
  insert into public.runs as r (uid, night, name, score, hour, survived)
  values (p_uid, p_night, p_name, p_score, p_hour, p_survived)
  on conflict (night, uid) do update
    set name = excluded.name, score = excluded.score, hour = excluded.hour, survived = excluded.survived
    where excluded.score > r.score;
$$;
revoke all on function public.keep_best_run from public, anon, authenticated;
grant execute on function public.keep_best_run to service_role;

-- finding a friend by code, and the players a reminder may be due to
create unique index if not exists players_code on public.players ((data->>'code'));
create index if not exists players_last on public.players ((data->'last')) where data->'notify' = 'true'::jsonb;
