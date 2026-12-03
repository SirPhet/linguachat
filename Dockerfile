# สร้าง image สำหรับขึ้น cloud (Render ฯลฯ): build หน้าเว็บ → build API → image ขนาดเล็กสำหรับรัน

# 1) Presentation Layer: React → wwwroot
FROM node:22-alpine AS web
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# 2) Domain + Data Access Layer: ASP.NET + EF Core
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src/backend
COPY backend/LinguaChat.Api/LinguaChat.Api.csproj LinguaChat.Api/
COPY backend/LinguaChat.Data/LinguaChat.Data.csproj LinguaChat.Data/
RUN dotnet restore LinguaChat.Api/LinguaChat.Api.csproj
COPY backend/ ./
COPY --from=web /src/backend/LinguaChat.Api/wwwroot LinguaChat.Api/wwwroot
RUN dotnet publish LinguaChat.Api/LinguaChat.Api.csproj -c Release -o /app --no-restore

# 3) ตัวรันจริง
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /app ./
ENV PORT=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "LinguaChat.Api.dll"]
