# Frontend (Next.js) za produkciju.
# NEXT_PUBLIC_* adrese se upisuju u kod u vreme build-a, pa se prosledjuju kao build argumenti
# (javne adrese servisa, onako kako ih vidi pretrazivac).
# *_INTERNAL_URL, RESEND_API_KEY i CONTACT_TO_EMAIL se zadaju pri pokretanju (environment).

FROM node:24-alpine AS deps
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

FROM node:24-alpine AS build
WORKDIR /app
COPY --from=deps /app/node_modules ./node_modules
COPY . .

ARG NEXT_PUBLIC_AUTH_URL
ARG NEXT_PUBLIC_COURSES_URL
ARG NEXT_PUBLIC_GROUPS_URL
ARG NEXT_PUBLIC_PAYMENTS_URL
ARG NEXT_PUBLIC_DIRECTUS_URL
ARG NEXT_PUBLIC_SITE_URL
ENV NEXT_PUBLIC_SITE_URL=$NEXT_PUBLIC_SITE_URL \
    NEXT_PUBLIC_AUTH_URL=$NEXT_PUBLIC_AUTH_URL \
    NEXT_PUBLIC_COURSES_URL=$NEXT_PUBLIC_COURSES_URL \
    NEXT_PUBLIC_GROUPS_URL=$NEXT_PUBLIC_GROUPS_URL \
    NEXT_PUBLIC_PAYMENTS_URL=$NEXT_PUBLIC_PAYMENTS_URL \
    NEXT_PUBLIC_DIRECTUS_URL=$NEXT_PUBLIC_DIRECTUS_URL \
    NEXT_TELEMETRY_DISABLED=1

RUN npm run build

FROM node:24-alpine AS runner
WORKDIR /app
ENV NODE_ENV=production \
    NEXT_TELEMETRY_DISABLED=1 \
    PORT=3000 \
    HOSTNAME=0.0.0.0

COPY --from=build --chown=node:node /app/public ./public
COPY --from=build --chown=node:node /app/.next/standalone ./
COPY --from=build --chown=node:node /app/.next/static ./.next/static

USER node
EXPOSE 3000
CMD ["node", "server.js"]
