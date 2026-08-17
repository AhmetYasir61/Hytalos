// Standalone migration entry point so deploys can run schema changes without
// starting the HTTP server: `npm run migrate`.
import { migrate } from './db.js';

migrate();
console.log('[master] Schema is up to date.');
