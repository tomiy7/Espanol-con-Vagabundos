# QA testovi (Playwright)

Testovi rade nad **izolovanom kopijom**: posebne prazne baze, poseban RabbitMQ i Mailpit, kopija kataloga kurseva. Glavne baze se ne menjaju, a mejlovi ne izlaze sa računara. Jedini test koji dira `http://localhost:3000` je `[BUG-01]` (samo otvara početnu).

| Port | Šta je |
|---|---|
| 3100 | sajt (produkcioni build kopije) |
| 3101 | isti sajt, ali mu Courses i Directus „ne rade” |
| 5101-5104 | proxy ka QA servisima (menja samo `Origin`, jer CORS dozvoljava samo `:3000`) |
| 8125 | Mailpit za QA mejlove |

## Pokretanje (Git Bash, iz korena repoa; lokalni Docker servisi moraju da rade)

```bash
# 1. backend
C="docker compose -f tests/qa-env/compose.yml --env-file .env"
$C up -d db rabbitmq mailpit && sleep 15
docker exec coursesdb  pg_dump    -U postgres coursesdb  | docker exec -i qa-ecv-db-1 psql -q -U postgres coursesdb
docker exec paymentsdb pg_dump -s -U postgres paymentsdb | docker exec -i qa-ecv-db-1 psql -q -U postgres paymentsdb
$C up -d
node tests/qa-env/cors-proxy.mjs &

# 2. kopija frontenda van repoa; u njenom .env.local: portovi 5001-5004 -> 5101-5104,
#    RESEND_API_KEY i CONTACT_TO_EMAIL PRAZNI (inače testovi šalju prave mejlove!)
#    npm ci && npm run build && cp -r public .next/standalone/ && cp -r .next/static .next/standalone/.next/
cd <kopija>/.next/standalone
PORT=3100 HOSTNAME=localhost node server.js &
PORT=3101 HOSTNAME=localhost COURSES_INTERNAL_URL=http://127.0.0.1:5199 DIRECTUS_INTERNAL_URL=http://127.0.0.1:1 node server.js &

# 3. testovi (iz korena repoa); seed prvi put mora ručno, posle se osvežava sam
node tests/qa-env/seed.mjs
npx playwright test
npx playwright test -g "BUG-03" --project=chromium   # jedan bag
npx playwright show-report                           # screenshot i trace za svaki pad
```

Gašenje: `docker compose -f tests/qa-env/compose.yml --env-file .env down -v` (briše samo `qa-ecv` kontejnere i njihove podatke).

Testovi `[BUG-xx]` namerno padaju dok se bag ne popravi; opisi su u `QA_REPORT.md`.
