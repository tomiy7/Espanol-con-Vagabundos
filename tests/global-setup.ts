import { execFileSync } from 'node:child_process';
import path from 'node:path';

// Osvezava QA naloge i tokene (samo u izolovanoj QA bazi).
export default function globalSetup() {
  execFileSync('node', [path.join(__dirname, 'qa-env', 'seed.mjs')], { stdio: 'inherit' });
}
