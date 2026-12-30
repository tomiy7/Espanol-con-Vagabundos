// Pravi QA naloge i grupe SAMO u izolovanoj QA bazi (kontejner qa-ecv-db-1). Upisuje tests/.auth/seed.json.
import { execFileSync } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const AUTH = 'http://127.0.0.1:5201', COURSES = 'http://127.0.0.1:5202', GROUPS = 'http://127.0.0.1:5203', PAY = 'http://127.0.0.1:5204';
const PASSWORD = 'Lozinka1!';
const sql = (db, q) => execFileSync('docker', ['exec', 'qa-ecv-db-1', 'psql', '-U', 'postgres', '-d', db, '-tAc', q], { encoding: 'utf8' }).trim();

async function call(base, method, path, body, token) {
  const r = await fetch(base + path, { method, headers: { 'Content-Type': 'application/json', ...(token && { Authorization: `Bearer ${token}` }) }, body: body && JSON.stringify(body) });
  const text = await r.text();
  if (!r.ok) throw new Error(`${method} ${path} -> ${r.status} ${text}`);
  return text ? JSON.parse(text) : null;
}

async function account(username, role, gender = 'Female') {
  if (!sql('authdb', `select 1 from users where username='${username}'`)) {
    await call(AUTH, 'POST', '/auth/register', { username, email: `${username}@example.test`, phone: '0612345678', password: PASSWORD, confirmPassword: PASSWORD, firstName: 'Qa' + username.slice(3), lastName: 'Test', gender });
  }
  sql('authdb', `update users set email_confirmed=true, role='${role}' where username='${username}'`);
  const t = await call(AUTH, 'POST', '/auth/login', { identifier: username, password: PASSWORD });
  return { ...t, id: sql('authdb', `select id from users where username='${username}'`), username, email: `${username}@example.test` };
}

const out = { password: PASSWORD };
out.admin = await account('qa_admin', 'admin');
out.professor = await account('qa_prof', 'professor', 'Male');
out.student = await account('qa_student', 'student');
out.active = await account('qa_active', 'student');
out.pending = await account('qa_pending', 'student');
const fillers = [await account('qa_fill1', 'student'), await account('qa_fill2', 'student')];

const [course] = await call(COURSES, 'GET', '/courses');
out.courseId = course.id;
out.lessons = (await call(COURSES, 'GET', `/courses/${course.id}`)).lessons.map((l) => ({ id: l.id, title: l.title }));

// Payments ne primenjuje migracije sam: sema se kopira iz lokalnog paymentsdb (samo sema).
const mk = async (time) => (await call(GROUPS, 'POST', '/groups', { courseId: course.id, slots: ['Monday', 'Wednesday', 'Friday'].map((d) => ({ dayOfWeek: d, time, professorId: out.professor.id })), formationWindowDays: 30 }, out.admin.accessToken)).groupId;
const mine = await call(GROUPS, 'GET', '/enrollments/mine', undefined, out.active.accessToken);
if (!mine.length) {
  out.activeGroup = await mk('09:00:00');
  for (const u of [out.active, ...fillers]) await call(GROUPS, 'POST', `/groups/${out.activeGroup}/members`, { userId: u.id }, out.admin.accessToken);
  await call(GROUPS, 'POST', `/groups/${out.activeGroup}/start`, { force: true }, out.admin.accessToken);
  out.openGroup = await mk('11:00:00');
  await call(GROUPS, 'POST', `/groups/${out.openGroup}/members`, { userId: out.pending.id }, out.admin.accessToken);
  await call(PAY, 'POST', '/payments', { courseId: course.id, productType: 'Course', payerName: 'Qa Student', amount: 39400, currency: 'RSD' }, out.student.accessToken).catch((e) => console.log('payment seed:', e.message));
} else {
  out.activeGroup = mine[0].groupId;
  out.openGroup = (await call(GROUPS, 'GET', '/enrollments/mine', undefined, out.pending.accessToken))[0].groupId;
}

const dir = fileURLToPath(new URL('../.auth/', import.meta.url));
mkdirSync(dir, { recursive: true });
writeFileSync(dir + 'seed.json', JSON.stringify(out, null, 2));
writeFileSync(dir + '.gitignore', '*\n');
console.log('seed ok', out.courseId, out.activeGroup, out.openGroup);
