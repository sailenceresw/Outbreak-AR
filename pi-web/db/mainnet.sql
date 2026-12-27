-- The same tables again for the Mainnet game, in a schema of their own, so test payments never unlock real goods.
-- Made from schema.sql. The Mainnet site reads them with DB_SCHEMA=mainnet.

create schema if not exists mainnet;
grant usage on schema mainnet to service_role;

create table if not exists mainnet.players (
  uid  text primary key,
  rev  integer not null,
  data jsonb   not null
);

create table if not exists mainnet.runs (
  night    integer not null,
  uid      text    not null,
  name     text    not null,
  score    integer not null check (score >= 0),
  hour     integer not null check (hour between 0 and 5),
  survived boolean not null,
  primary key (night, uid)
);
create index if not exists runs_board on mainnet.runs (night, score desc);

create table if not exists mainnet.fallen (
  id       uuid primary key,
  night    integer not null,
  uid      text    not null,
  name     text    not null,
  hour     integer not null,
  words    text    not null,
  cured_by text,
  fell_at  timestamptz not null default now()
);
create index if not exists fallen_tonight on mainnet.fallen (night, fell_at desc);

create table if not exists mainnet.payments (
  id       text primary key,
  uid      text    not null,
  product  text    not null,
  amount   numeric not null,
  status   text    not null,
  txid     text,
  made_at  timestamptz not null default now()
);

alter table mainnet.players  enable row level security;
alter table mainnet.runs     enable row level security;
alter table mainnet.fallen   enable row level security;
alter table mainnet.payments enable row level security;
revoke all on mainnet.players, mainnet.runs, mainnet.fallen, mainnet.payments from anon, authenticated;
grant select, insert, update, delete on mainnet.players, mainnet.runs, mainnet.fallen, mainnet.payments to service_role;

create or replace function mainnet.keep_best_run(p_uid text, p_night integer, p_name text, p_score integer, p_hour integer, p_survived boolean)
returns void language sql set search_path = '' as $$
  insert into mainnet.runs as r (uid, night, name, score, hour, survived)
  values (p_uid, p_night, p_name, p_score, p_hour, p_survived)
  on conflict (night, uid) do update
    set name = excluded.name, score = excluded.score, hour = excluded.hour, survived = excluded.survived
    where excluded.score > r.score;
$$;
revoke all on function mainnet.keep_best_run from public, anon, authenticated;
grant execute on function mainnet.keep_best_run to service_role;

-- lets the web API see the schema; only service_role holds any rights in it
alter role authenticator set pgrst.db_schemas = 'public, graphql_public, mainnet';
notify pgrst, 'reload config';
notify pgrst, 'reload schema';

-- finding a friend by code, and the players a reminder may be due to
create unique index if not exists players_code on mainnet.players ((data->>'code'));
create index if not exists players_last on mainnet.players ((data->'last')) where data->'notify' = 'true'::jsonb;
