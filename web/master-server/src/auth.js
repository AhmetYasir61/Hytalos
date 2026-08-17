import argon2 from 'argon2';
import jwt from 'jsonwebtoken';
import { randomBytes, createHash, randomUUID } from 'node:crypto';
import { db, now } from './db.js';

const ACCESS_TTL_SECONDS = 15 * 60;
const REFRESH_TTL_SECONDS = 30 * 24 * 60 * 60;

// Refusing to boot without a secret is deliberate: a default secret in production
// would let anyone mint a valid token for any account.
const JWT_SECRET = process.env.FW_JWT_SECRET;
if (!JWT_SECRET || JWT_SECRET.length < 32) {
  throw new Error('FW_JWT_SECRET must be set to at least 32 characters. See .env.example.');
}

export const hashPassword = (plain) => argon2.hash(plain, { type: argon2.argon2id });
export const verifyPassword = (hash, plain) => argon2.verify(hash, plain);

/** Tokens are stored hashed so a database leak does not hand out live sessions. */
export const hashToken = (token) => createHash('sha256').update(token).digest('hex');

export function issueAccessToken(user) {
  const expiresAt = now() + ACCESS_TTL_SECONDS;
  const token = jwt.sign(
    { sub: user.id, username: user.username, editorAccess: !!user.editor_access },
    JWT_SECRET,
    { expiresIn: ACCESS_TTL_SECONDS },
  );
  return { token, expiresAt };
}

export function issueRefreshToken(userId) {
  const token = randomBytes(48).toString('base64url');
  db.prepare(
    'INSERT INTO refresh_tokens (token_hash, user_id, expires_at, created_at) VALUES (?, ?, ?, ?)',
  ).run(hashToken(token), userId, now() + REFRESH_TTL_SECONDS, now());
  return token;
}

export function consumeRefreshToken(token) {
  const hash = hashToken(token);
  const row = db.prepare('SELECT * FROM refresh_tokens WHERE token_hash = ?').get(hash);
  if (!row) return null;

  // Single-use: rotating on every refresh means a stolen token is useful at most once,
  // and the theft is detectable because the legitimate client's next refresh fails.
  db.prepare('DELETE FROM refresh_tokens WHERE token_hash = ?').run(hash);

  if (row.expires_at < now()) return null;
  return db.prepare('SELECT * FROM users WHERE id = ?').get(row.user_id) ?? null;
}

export function publicProfile(user) {
  return {
    userId: user.id,
    username: user.username,
    email: user.email,
    editorAccess: !!user.editor_access,
    avatarUrl: '',
  };
}

/** Express middleware: requires a valid access token. */
export function requireAuth(req, res, next) {
  const header = req.get('authorization') ?? '';
  const token = header.startsWith('Bearer ') ? header.slice(7) : null;
  if (!token) return res.status(401).json({ error: 'Missing bearer token.' });

  try {
    req.user = jwt.verify(token, JWT_SECRET);
    return next();
  } catch {
    return res.status(401).json({ error: 'Invalid or expired token.' });
  }
}

/** Express middleware: authenticates a dedicated server by its host token. */
export function requireHost(req, res, next) {
  const header = req.get('authorization') ?? '';
  const token = header.startsWith('Bearer ') ? header.slice(7) : null;
  if (!token) return res.status(401).json({ error: 'Missing host token.' });

  const host = db
    .prepare('SELECT * FROM hosts WHERE token_hash = ? AND revoked_at IS NULL')
    .get(hashToken(token));

  if (!host) return res.status(401).json({ error: 'Unknown or revoked host token.' });

  req.host = host;
  return next();
}

export function createHostToken(ownerId, label) {
  const token = randomBytes(32).toString('base64url');
  const id = randomUUID();
  db.prepare(
    'INSERT INTO hosts (id, owner_id, label, token_hash, created_at) VALUES (?, ?, ?, ?, ?)',
  ).run(id, ownerId, label, hashToken(token), now());
  // Returned once and never recoverable — only the hash is stored.
  return { id, token };
}
