
# worldbank-elt

Pipeline ELT de indicadores económicos y sociales del Banco Mundial: extracción resiliente, staging en MySQL, promoción a una tabla analítica limpia y auditoría de cada corrida.

## Problema

Los datos del Banco Mundial llegan crudos, paginados, con países mezclados con agregados (regiones, grupos de ingreso) y con valores nulos. Consumirlos directamente produce métricas duplicadas y series incompletas.

## Solución

Un Worker en .NET extrae cuatro indicadores (PIB, población, PIB per cápita, esperanza de vida) para 2000–presente, carga todo a staging y promueve solo filas válidas de países reales a la tabla analítica. Cada corrida queda registrada en `corridas_auditoria` con conteos y duración, que es la base del Monitor de Salud (proyecto 3).

## Demo

- **Video demo**: https://youtu.be/jD6TI_6kVX4
- **Demo live**: https://worldbank-elt-frontend.onrender.com
- **API**: https://worldbank-elt.onrender.com
- **Health check**: https://worldbank-elt.onrender.com/health

![Explorador del Banco Mundial](docs/img/frontend.png)

> Nota: los servicios corren en el plan gratuito de Render, así que el primer acceso tras un periodo de inactividad puede tardar ~30 s en despertar.

## Stack

- .NET 10 (Worker + Web API)
- C# con comentarios en español
- MySQL 8.4 (local y Aiven en producción)
- Dapper + MySqlConnector
- Serilog (logging a consola y archivo diario)
- Polly vía `Microsoft.Extensions.Http.Resilience` (retry, timeout, circuit breaker)
- Svelte + Vite
- Docker (Render Web Service)
- Render (API + Static Site) + Aiven (MySQL)

## Arquitectura
API Banco Mundial
│ HTTP (Polly: retry 4x, timeout 30s, circuit breaker)
▼
Worker (BackgroundService)
│ Extract → Load → Transform
▼
MySQL (local o Aiven)
stg_indicadores (crudo)
paises (dimensión, separa países reales de agregados)
indicadores (tabla limpia, consultada por la API)
corridas_auditoria (auditoría por corrida)
│
▼
Web API (.NET) ──GET──▶ Frontend Svelte

text

Capas del código:
- `src/WorldBankElt.Core`: modelos, conexión MySQL, repositorios.
- `src/WorldBankElt.Worker`: servicio ELT y cliente del Banco Mundial.
- `src/WorldBankElt.Api`: endpoints de solo lectura.
- `frontend`: Svelte + Vite.

## Endpoints

- `GET /api/paises?incluirAgregados=false`
- `GET /api/indicadores/{codigo}/serie/{pais}`
- `GET /api/indicadores/{codigo}/ranking?anio=2022&top=10`
- `GET /api/corridas?cantidad=20`
- `GET /salud`
- `GET /health`

## Variables de entorno

Ver `.env.example`:
MYSQL_HOST=localhost
MYSQL_PORT=3306
MYSQL_DATABASE=worldbank_elt
MYSQL_USER=elt_user
MYSQL_PASSWORD=
BANCO_MUNDIAL_URL=https://api.worldbank.org/v2/

text

En producción (Render), además:
- `ASPNETCORE_ENVIRONMENT=Production`
- `FRONTEND_URL=https://worldbank-elt-frontend.onrender.com` (para CORS)
- `PORT` (inyectado por Render automáticamente)

## Cómo correr en local

```bash
# 1. Base de datos
mysql -u elt_user worldbank_elt < sql/01_esquema.sql

# 2. ELT (una corrida)
set -a; source .env; set +a
EJECUTAR_UNA_VEZ=true dotnet run --project src/WorldBankElt.Worker

# 3. API
dotnet run --project src/WorldBankElt.Api --urls http://localhost:5080

# 4. Frontend
cd frontend
npm install
npm run dev
Logging y manejo de errores
Serilog escribe a consola y a logs/worker-YYYYMMDD.log (rotación diaria).

Niveles ruidosos (System.Net.Http, Polly, Microsoft.Extensions.Http) bajados a Warning.

try/catch en puntos críticos: descarga HTTP, corrida del ELT (registra FALLIDA con el mensaje en corridas_auditoria) y arranque del Worker/API.

Resultados (una corrida)
27.144 filas extraídas

26.455 filas cargadas

689 nulos (sin dato en la API)

296 países y agregados (217 países reales + 79 agregados)

Duración entre 52 y 110 s (base del monitoreo en el proyecto 3)

Estructura
text
src/WorldBankElt.Core/     modelos, datos, consultas
src/WorldBankElt.Worker/   ELT programado
src/WorldBankElt.Api/      endpoints GET
sql/                       esquema
frontend/                  Svelte + Vite
docs/                      documentación e imágenes
Challenges & Learnings
Dapper y records: los records posicionales exigen coincidencia exacta de tipos; SMALLINT llega como Int16 y rompía la materialización. Pasé los DTOs de lectura a clases con setters.

Idempotencia: ON DUPLICATE KEY UPDATE más limpieza del staging anterior permite reejecutar el ELT sin duplicar datos.

Resiliencia: las opciones de Polly validan que SamplingDuration del circuit breaker sea al menos el doble del timeout por intento.

Credenciales: la clave de Aiven no aplica al MySQL local; en local se usa clave vacía y en producción va por variable de entorno. Las claves nunca van al repo (.env en .gitignore).

Rendimiento: insertar por lotes con Chunk(500) redujo la carga de staging de minutos a segundos.

Deploy: Render inyecta PORT en tiempo de ejecución; hay que leerlo y escuchar en 0.0.0.0. Aiven exige SSL, así que la cadena de conexión lleva SslMode=Preferred.

Svelte 5: los handlers on:click de Svelte 4 dan warnings; onclick es la forma actual. Las variables CSS en :root no aplican a componentes con scoped styles; van dentro del contenedor raíz.

Topics
dotnet · csharp · mysql · elt · etl-pipeline · dapper · polly · serilog · world-bank · api-rest · svelte · data-engineering

Autor
Juan Quiterio — github.com/johnanerson0979-collab
EOF

Verificar
echo "--- DEMO ---"
grep -A 12 "## Demo" README.md
echo "--- AUTOR ---"
grep -A 2 "## Autor" README.md

Commit y push
git add README.md docs/img/frontend.png .gitignore
git commit -m "README completo: problema, solución, demo, arquitectura y challenges (Fase 3)"
git push origin main

text

**Qué esperar**:

- Sección `## Demo` con los 4 links, la línea `![Explorador del Banco Mundial](docs/img/frontend.png)` y la nota.
- Autor con `johnanerson0979-collab`.
- `git push` sube README.md, la imagen y el `.gitignore` actualizado (que tenía el `.env.aiven` añadido y aún no se había commiteado).

**Después de esto, el P1 está cerrado al 100%** salvo los topics (2 min en GitHub: Settings → Topics, pega la lista de arriba).

Pégame el `--- DEMO ---` y el `--- AUTOR ---` para confirmar que quedó bien, y con eso pasamos al P3.
