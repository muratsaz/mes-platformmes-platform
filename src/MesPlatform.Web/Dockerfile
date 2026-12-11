# Stage 1: Build React SPA with Vite
FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .

# Keep empty so the frontend uses relative /api and /hubs paths proxied by Nginx
ENV VITE_API_BASE_URL=

RUN npm run build

# Stage 2: Serve static assets via Nginx
FROM nginx:1.27-alpine AS final

COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 80

CMD ["nginx", "-g", "daemon off;"]
