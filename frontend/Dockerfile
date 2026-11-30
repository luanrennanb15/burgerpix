# ---------- Build ----------
# Imagem "slim" (glibc): o TypeScript 7, o oxlint e o bundler do Vite usam binários nativos.
FROM node:22-slim AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .
# Vazio = o front chama /api no mesmo domínio (o nginx abaixo faz o proxy para a API).
ARG VITE_API_URL=""
ENV VITE_API_URL=$VITE_API_URL
RUN npm run build

# ---------- Servidor estático ----------
FROM nginx:1.27-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
