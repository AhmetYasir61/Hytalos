import Database from 'better-sqlite3';
import { mkdirSync } from 'node:fs';
import { dirname } from 'node:path';

const DB_PATH = process.env.FW_DB_PATH ?? './data/firewing.db';

mkdirSync(dirname(DB_PATH), { recursive: true });

export const db = new Database(DB_PATH);

// WAL keeps the heartbeat writes from blocking the (much more frequent) list reads.
db.pragma('journal_mode = WAL');
db.pragma('foreign_keys = ON');

export function migrate() {
  db.exec(`
    CREATE TABLE IF NOT EXISTS users (
      id             TEXT PRIMARY KEY,
      username       TEXT NOT NULL UNIQUE COLLATE NOCASE,
      email          TEXT NOT NULL UNIQUE COLLATE NOCASE,
      password_hash  TEXT NOT NULL,
      editor_access  INTEGER NOT NULL DEFAULT 0,
      created_at     INTEGER NOT NULL,
      banned_at      INTEGER
    );

    CREATE TABLE IF NOT EXISTS refresh_tokens (
      token_hash  TEXT PRIMARY KEY,
      user_id     TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
      expires_at  INTEGER NOT NULL,
      created_at  INTEGER NOT NULL
    );
    CREATE INDEX IF NOT EXISTS idx_refresh_user ON refresh_tokens(user_id);

    -- A "host" is a registered machine allowed to publish a server listing.
    -- Its token is what stops anyone from listing a server they do not run.
    CREATE TABLE IF NOT EXISTS hosts (
      id          TEXT PRIMARY KEY,
      owner_id    TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
      label       TEXT NOT NULL,
      token_hash  TEXT NOT NULL UNIQUE,
      created_at  INTEGER NOT NULL,
      revoked_at  INTEGER
    );

    CREATE TABLE IF NOT EXISTS servers (
      id             TEXT PRIMARY KEY,
      host_id        TEXT NOT NULL REFERENCES hosts(id) ON DELETE CASCADE,
      name           TEXT NOT NULL,
      ip             TEXT NOT NULL,
      port           INTEGER NOT NULL,
      map_id         TEXT,
      map_name       TEXT,
      game_mode      TEXT,
      players        INTEGER NOT NULL DEFAULT 0,
      max_players    INTEGER NOT NULL DEFAULT 0,
      region         TEXT,
      passworded     INTEGER NOT NULL DEFAULT 0,
      official       INTEGER NOT NULL DEFAULT 0,
      version        TEXT,
      tags           TEXT,
      last_seen      INTEGER NOT NULL,
      UNIQUE(ip, port)
    );
    CREATE INDEX IF NOT EXISTS idx_servers_last_seen ON servers(last_seen);

    CREATE TABLE IF NOT EXISTS workshop_maps (
      id           TEXT PRIMARY KEY,
      author_id    TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
      map_id       TEXT NOT NULL,
      display_name TEXT NOT NULL,
      description  TEXT,
      body         TEXT NOT NULL,
      downloads    INTEGER NOT NULL DEFAULT 0,
      created_at   INTEGER NOT NULL,
      updated_at   INTEGER NOT NULL,
      UNIQUE(author_id, map_id)
    );
  `);
}

export const now = () => Math.floor(Date.now() / 1000);
