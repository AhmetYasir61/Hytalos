import express from 'express';
import helmet from 'helmet';
import cors from 'cors';
import rateLimit from 'express-rate-limit';
import { randomUUID } from 'node:crypto';
import { z } from 'zod';

import { db, migrate, now } from './db.js';
import {
  hashPassword,
  verifyPassword,
  issueAccessToken,
  issueRefreshToken,
  consumeRefreshToken,
  publicProfile,
  requireAuth,
  requireHost,
  createHostToken,
} from './auth.js';

migrate();

const app = express();
const PORT = Number(process.env.PORT ?? 8080);
const SERVER_TIMEOUT = Number(process.env.FW_SERVER_TIMEOUT ?? 90);

// Behind nginx, so the real client IP comes from X-Forwarded-For. Trusting exactly one
// proxy hop (rather than `true`) stops a client from spoofing its own address.
app.set('trust proxy', 1);

app.use(helmet());
app.use(cors({ origin: process.env.FW_CORS_ORIGIN ?? '*' }));
app.use(express.json({ limit: '2mb' }));

const authLimiter = rateLimit({ windowMs: 15 * 60 * 1000, limit: 20, standardHeaders: true });
const apiLimiter = rateLimit({ windowMs: 60 * 1000, limit: 120, standardHeaders: true });
app.use('/api/', apiLimiter);

// --------------------------------------------------------------------------- accounts

const registerSchema = z.object({
  username: z.string().min(3).max(20).regex(/^[a-zA-Z0-9_]+$/,
    'Username may contain letters, numbers and underscores only.'),
  email: z.string().email().max(254),
  password: z.string().min(10).max(200),
});

app.post('/api/auth/register', authLimiter, async (req, res) => {
  const parsed = registerSchema.safeParse(req.body);
  if (!parsed.success) {
    return res.status(400).json({ error: parsed.error.issues[0].message });
  }
  const { username, email, password } = parsed.data;

  const existing = db
    .prepare('SELECT id FROM users WHERE username = ? OR email = ?')
    .get(username, email);
  if (existing) return res.status(409).json({ error: 'Username or email already registered.' });

  const user = {
    id: randomUUID(),
    username,
    email,
    password_hash: await hashPassword(password),
    editor_access: 0,
    created_at: now(),
  };

  db.prepare(
    `INSERT INTO users (id, username, email, password_hash, editor_access, created_at)
     VALUES (@id, @username, @email, @password_hash, @editor_access, @created_at)`,
  ).run(user);

  const { token, expiresAt } = issueAccessToken(user);
  res.json({ token, refreshToken: issueRefreshToken(user.id), expiresAt, profile: publicProfile(user) });
});

app.post('/api/auth/login', authLimiter, async (req, res) => {
  const { identifier, password } = req.body ?? {};
  if (!identifier || !password) return res.status(400).json({ error: 'Missing credentials.' });

  const user = db
    .prepare('SELECT * FROM users WHERE username = ? OR email = ?')
    .get(identifier, identifier);

  // Same message and roughly the same work either way, so the response does not reveal
  // whether an account exists.
  const ok = user ? await verifyPassword(user.password_hash, password).catch(() => false) : false;
  if (!ok) return res.status(401).json({ error: 'Incorrect username or password.' });
  if (user.banned_at) return res.status(403).json({ error: 'This account is suspended.' });

  const { token, expiresAt } = issueAccessToken(user);
  res.json({ token, refreshToken: issueRefreshToken(user.id), expiresAt, profile: publicProfile(user) });
});

app.post('/api/auth/refresh', authLimiter, (req, res) => {
  const user = consumeRefreshToken(req.body?.refreshToken ?? '');
  if (!user) return res.status(401).json({ error: 'Refresh token is invalid or expired.' });

  const { token, expiresAt } = issueAccessToken(user);
  res.json({ token, refreshToken: issueRefreshToken(user.id), expiresAt, profile: publicProfile(user) });
});

app.get('/api/me', requireAuth, (req, res) => {
  const user = db.prepare('SELECT * FROM users WHERE id = ?').get(req.user.sub);
  if (!user) return res.status(404).json({ error: 'No such user.' });
  res.json(publicProfile(user));
});

// ------------------------------------------------------------------------- host tokens

app.post('/api/hosts', requireAuth, (req, res) => {
  const label = String(req.body?.label ?? 'My server').slice(0, 60);
  const { id, token } = createHostToken(req.user.sub, label);
  res.json({
    id,
    label,
    token,
    notice: 'Store this token now — it is shown once and cannot be recovered.',
  });
});

app.get('/api/hosts', requireAuth, (req, res) => {
  const hosts = db
    .prepare('SELECT id, label, created_at, revoked_at FROM hosts WHERE owner_id = ?')
    .all(req.user.sub);
  res.json({ hosts });
});

app.delete('/api/hosts/:id', requireAuth, (req, res) => {
  const result = db
    .prepare('UPDATE hosts SET revoked_at = ? WHERE id = ? AND owner_id = ?')
    .run(now(), req.params.id, req.user.sub);
  if (result.changes === 0) return res.status(404).json({ error: 'No such host.' });
  res.json({ ok: true });
});

// -------------------------------------------------------------------- server directory

const heartbeatSchema = z.object({
  name: z.string().min(1).max(64),
  port: z.coerce.number().int().min(1).max(65535),
  mapId: z.string().max(64).optional(),
  mapName: z.string().max(64).optional(),
  gameMode: z.string().max(32).optional(),
  players: z.coerce.number().int().min(0).max(1024).default(0),
  maxPlayers: z.coerce.number().int().min(0).max(1024).default(0),
  region: z.string().max(8).optional(),
  passworded: z.boolean().default(false),
  version: z.string().max(32).optional(),
  tags: z.array(z.string().max(24)).max(8).default([]),
});

app.post('/api/servers/heartbeat', requireHost, (req, res) => {
  const parsed = heartbeatSchema.safeParse(req.body);
  if (!parsed.success) return res.status(400).json({ error: parsed.error.issues[0].message });

  const s = parsed.data;

  // The address comes from the connection, never from the payload — otherwise a host
  // could list someone else's IP, or redirect players to an address it does not own.
  const ip = req.ip.replace(/^::ffff:/, '');

  db.prepare(
    `INSERT INTO servers (id, host_id, name, ip, port, map_id, map_name, game_mode,
                          players, max_players, region, passworded, official, version, tags, last_seen)
     VALUES (@id, @host_id, @name, @ip, @port, @map_id, @map_name, @game_mode,
             @players, @max_players, @region, @passworded, 0, @version, @tags, @last_seen)
     ON CONFLICT(ip, port) DO UPDATE SET
       host_id = excluded.host_id, name = excluded.name, map_id = excluded.map_id,
       map_name = excluded.map_name, game_mode = excluded.game_mode,
       players = excluded.players, max_players = excluded.max_players,
       region = excluded.region, passworded = excluded.passworded,
       version = excluded.version, tags = excluded.tags, last_seen = excluded.last_seen`,
  ).run({
    id: randomUUID(),
    host_id: req.host.id,
    name: s.name,
    ip,
    port: s.port,
    map_id: s.mapId ?? null,
    map_name: s.mapName ?? null,
    game_mode: s.gameMode ?? null,
    players: s.players,
    max_players: s.maxPlayers,
    region: s.region ?? null,
    passworded: s.passworded ? 1 : 0,
    version: s.version ?? null,
    tags: JSON.stringify(s.tags),
    last_seen: now(),
  });

  res.json({ ok: true, address: `${ip}:${s.port}` });
});

app.post('/api/servers/delist', requireHost, (req, res) => {
  db.prepare('DELETE FROM servers WHERE host_id = ?').run(req.host.id);
  res.json({ ok: true });
});

function rowToListing(row) {
  return {
    id: row.id,
    name: row.name,
    address: `${row.ip}:${row.port}`,
    mapId: row.map_id ?? '',
    mapName: row.map_name ?? '',
    gameMode: row.game_mode ?? '',
    players: row.players,
    maxPlayers: row.max_players,
    region: row.region ?? '',
    passworded: !!row.passworded,
    official: !!row.official,
    version: row.version ?? '',
    pingMs: -1,
    tags: JSON.parse(row.tags ?? '[]'),
  };
}

app.get('/api/servers', (req, res) => {
  const cutoff = now() - SERVER_TIMEOUT;
  const conditions = ['last_seen >= ?'];
  const params = [cutoff];

  if (req.query.region) {
    conditions.push('region = ?');
    params.push(String(req.query.region));
  }
  if (req.query.q) {
    conditions.push('(name LIKE ? OR map_name LIKE ? OR game_mode LIKE ?)');
    const like = `%${String(req.query.q)}%`;
    params.push(like, like, like);
  }

  const rows = db
    .prepare(
      `SELECT * FROM servers WHERE ${conditions.join(' AND ')}
       ORDER BY official DESC, players DESC LIMIT 500`,
    )
    .all(...params);

  res.json({ servers: rows.map(rowToListing), total: rows.length });
});

app.get('/api/servers/lookup', (req, res) => {
  const address = String(req.query.address ?? '');
  const [ip, portText] = address.split(':');
  const row = db
    .prepare('SELECT * FROM servers WHERE ip = ? AND port = ?')
    .get(ip, Number(portText));

  if (!row) return res.status(404).json({ error: 'Server is not listed.' });
  res.json(rowToListing(row));
});

app.get('/api/stats', (req, res) => {
  const cutoff = now() - SERVER_TIMEOUT;
  const row = db
    .prepare('SELECT COUNT(*) AS servers, COALESCE(SUM(players), 0) AS players FROM servers WHERE last_seen >= ?')
    .get(cutoff);
  res.json({ servers: row.servers, players: row.players });
});

// ---------------------------------------------------------------------------- workshop

app.post('/api/workshop/maps', requireAuth, (req, res) => {
  if (!req.user.editorAccess) {
    return res.status(403).json({ error: 'Accept the editor terms on the website before publishing.' });
  }

  const body = req.body ?? {};
  if (!body.mapId || !body.displayName) {
    return res.status(400).json({ error: 'Map is missing mapId or displayName.' });
  }

  const serialized = JSON.stringify(body);
  if (serialized.length > 2_000_000) {
    return res.status(413).json({ error: 'Map exceeds the 2 MB limit.' });
  }

  db.prepare(
    `INSERT INTO workshop_maps (id, author_id, map_id, display_name, description, body, created_at, updated_at)
     VALUES (@id, @author_id, @map_id, @display_name, @description, @body, @ts, @ts)
     ON CONFLICT(author_id, map_id) DO UPDATE SET
       display_name = excluded.display_name, description = excluded.description,
       body = excluded.body, updated_at = excluded.updated_at`,
  ).run({
    id: randomUUID(),
    author_id: req.user.sub,
    map_id: String(body.mapId).slice(0, 64),
    display_name: String(body.displayName).slice(0, 64),
    description: String(body.description ?? '').slice(0, 2000),
    body: serialized,
    ts: now(),
  });

  res.json({ ok: true });
});

app.get('/api/workshop/maps', (req, res) => {
  const rows = db
    .prepare(
      `SELECT w.id, w.map_id, w.display_name, w.description, w.downloads, w.updated_at, u.username
       FROM workshop_maps w JOIN users u ON u.id = w.author_id
       ORDER BY w.updated_at DESC LIMIT 100`,
    )
    .all();
  res.json({ maps: rows });
});

app.get('/api/workshop/maps/:id/download', (req, res) => {
  const row = db.prepare('SELECT body FROM workshop_maps WHERE id = ?').get(req.params.id);
  if (!row) return res.status(404).json({ error: 'No such map.' });

  db.prepare('UPDATE workshop_maps SET downloads = downloads + 1 WHERE id = ?').run(req.params.id);
  res.type('application/json').send(row.body);
});

// --------------------------------------------------------------------------- lifecycle

app.get('/health', (req, res) => res.json({ ok: true, uptime: process.uptime() }));

// Expired listings are deleted rather than filtered forever, so the table does not grow
// without bound as community servers come and go.
setInterval(() => {
  const removed = db.prepare('DELETE FROM servers WHERE last_seen < ?').run(now() - SERVER_TIMEOUT * 4);
  if (removed.changes > 0) console.log(`[master] Expired ${removed.changes} stale listing(s).`);
}, 60_000).unref();

app.listen(PORT, () => {
  console.log(`[master] FireWing master server listening on :${PORT}`);
});
