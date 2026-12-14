
# worldbank-elt

> Pipeline ELT en .NET que extrae indicadores del Banco Mundial con reintentos y timeout, los carga en MySQL (staging → tabla analítica), separa países reales de agregados para no duplicar métricas, audita cada corrida y expone los datos mediante una API REST con un explorador en Svelte.

![.NET](https://img.shields.io/badge/.NET-10-512BD4) ![MySQL](https://img.shields.io/badge/MySQL-8.4-4479A1) ![Svelte](https://img.shields.io/badge/Svelte-5-FF3E00) ![Docker](https://img.shields.io/badge/Docker-Render-2496ED)

## Demo

| | |
|---|---|
| **Demo en vivo** | https://worldbank-elt-frontend.onrender.com |
| **API** | https://worldbank-elt.onrender.com (`GET /health`) |
| **Video** | https://youtu.be/jD6TI_6kVX4 |

> La demo corre en el plan gratuito de Render: el servicio duerme tras 15 minutos sin tráfico y la primera petición puede tardar ~30 s en despertarlo.

![Explorador del Banco Mundial](docs/img/frontend.png)

## El problema

Los datos del Banco Mundial llegan crudos, paginados y con tres trampas:

1. **Países mezclados con agregados.** Regiones y grupos de ingreso ("World", "Low income"…) vienen en el mismo listado que los países. Si se suman sin filtrar, las métricas se duplican.
2. **Valores nulos.** Hay años sin dato, y consumirlos tal cual produce series incompletas.
3. **Fallos silenciosos.** Una descarga puede romperse a medias y nadie se entera hasta que un número sale mal.

## La solución

Un Worker en .NET ejecuta el proceso ELT completo y lo deja auditado:

- **Extract**: descarga 4 indicadores (PIB, PIB per cápita, población, esperanza de vida) desde 2000, con paginación, reintentos, timeout y circuit breaker.
- **Load**: carga todo lo crudo a una tabla de *staging*, en lotes.
- **Transform**: promueve a la tabla analítica solo valores no nulos de países conocidos, de forma idempotente.
- **Auditoría**: cada corrida registra filas extraídas, cargadas, nulos, duración y error si falla.

Una Web API de solo lectura sirve los datos, y un frontend en Svelte permite explorarlos.

## Arquitectura

```text
  API Banco Mundial
        |
        |  HTTP  (Polly: retry 4x, timeout 30s, circuit breaker)
        v
  +-----------------------------+
  | Worker (BackgroundService)  |
  | Extract -> Load -> Transform|
  +-----------------------------+
        |
        v
  +-----------------------------------------------+
  | MySQL (local o Aiven)                         |
  |                                               |
  |  stg_indicadores     crudo, tal como llega    |
  |  paises              pais real vs agregado    |
  |  indicadores         tabla limpia (analitica) |
  |  corridas_auditoria  una fila por corrida     |
  +-----------------------------------------------+
        |
        |  lectura (Dapper)
        v
  +---------------------------+     GET / JSON / CORS     +------------------+
  | Web API (.NET)            | ------------------------> | Frontend Svelte  |
  | /api/paises               |                           | (Render Static)  |
  | /api/indicadores          |                           +------------------+
  | /api/corridas  /health    |
  +---------------------------+
```

El Worker y la API son procesos independientes que comparten la capa `Core`. La ingesta pesada nunca corre dentro de la API, así que las consultas se mantienen rápidas y livianas.

### Capas del código

| Proyecto | Responsabilidad |
|---|---|
| `src/WorldBankElt.Core` | Modelos, conexión MySQL, repositorios y consultas (Dapper) |
| `src/WorldBankElt.Worker` | Cliente del Banco Mundial y servicio ELT programado |
| `src/WorldBankElt.Api` | Endpoints de solo lectura, CORS y health check |
| `frontend/` | Explorador en Svelte 5 + Vite |
| `sql/` | Esquema de la base de datos |

## Modelo de datos

| Tabla | Rol |
|---|---|
| `stg_indicadores` | Staging: datos tal como llegan de la API |
| `paises` | Dimensión; `es_agregado` separa países reales (0) de regiones y grupos (1) |
| `indicadores` | Tabla analítica limpia. PK compuesta `(codigo_pais, codigo_indicador, anio)`, FK a `paises` |
| `corridas_auditoria` | Una fila por corrida: estado, conteos, duración, error |

Esquema completo en [`sql/01_esquema.sql`](sql/01_esquema.sql).

## Decisiones técnicas

- **Dapper + MySqlConnector en lugar de EF Core.** El SQL es explícito y optimizable, y consume menos RAM.
- **Staging antes de la tabla limpia.** Lo crudo queda disponible para auditar y la transformación es una sola sentencia SQL.
- **Idempotencia.** `ON DUPLICATE KEY UPDATE` y limpieza del staging anterior permiten reejecutar sin duplicar. Dos corridas seguidas dieron exactamente los mismos conteos.
- **Agregados separados, no borrados.** Se conservan en `paises` con `es_agregado = 1`; los rankings los excluyen para no contar dos veces.
- **Resiliencia con `Microsoft.Extensions.Http.Resilience`** (Polly por debajo): 4 reintentos, 30 s por intento, 2 min en total y circuit breaker.
- **Cargas por lotes.** `Chunk(500)` con un solo `INSERT` por lote redujo la carga a staging de minutos a segundos.
- **Svelte + Vite, sin SvelteKit y sin librerías de gráficos.** El gráfico es SVG propio, para mantener el frontend liviano.

## Resultados de una corrida real

| Métrica | Valor |
|---|---|
| Filas extraídas | 27.144 |
| Filas cargadas a `indicadores` | 26.455 |
| Nulos (sin dato en la API) | 689 |
| Países reales / agregados | 217 / 79 |
| Duración | 52 – 110 s |

Filas por indicador: PIB ≈ 6.572 · PIB per cápita ≈ 6.572 · esperanza de vida ≈ 6.525 · población ≈ 6.786.

## API

| Método | Ruta | Descripción |
|---|---|---|
| GET | `/api/paises?incluirAgregados=false` | Lista de países (agregados opcionales) |
| GET | `/api/indicadores/{codigo}/serie/{pais}` | Serie histórica de un indicador para un país |
| GET | `/api/indicadores/{codigo}/ranking?anio=2022&top=10` | Top N países reales en un año |
| GET | `/api/corridas?cantidad=20` | Últimas corridas del pipeline |
| GET | `/health` · `/salud` | Health check |

Indicadores: `NY.GDP.MKTP.CD` (PIB), `NY.GDP.PCAP.CD` (PIB per cápita), `SP.POP.TOTL` (población), `SP.DYN.LE00.IN` (esperanza de vida).

```bash
curl https://worldbank-elt.onrender.com/api/indicadores/NY.GDP.MKTP.CD/serie/DOM
```

## Frontend

Un solo componente (`frontend/src/lib/WorldBankExplorer.svelte`) con:

- **Trayectoria por país** y **comparativa anual** (ranking).
- Selector de indicador y país, con opción de incluir regiones.
- Gráfico SVG con tooltips y un insight automático (tendencia y variación porcentual desde el primer año).
- Tabla detallada bajo demanda.
- Panel con el estado de la última corrida del pipeline.

## Ejecutar en local

Requisitos: .NET 10 SDK, MySQL 8.x, Node 20+.

```bash
# 1. Base de datos (crear la base y el usuario antes)
mysql -u elt_user worldbank_elt < sql/01_esquema.sql

# 2. ELT: una corrida
cp .env.example .env
set -a; source .env; set +a
EJECUTAR_UNA_VEZ=true dotnet run --project src/WorldBankElt.Worker

# 3. API
dotnet run --project src/WorldBankElt.Api --urls http://localhost:5080

# 4. Frontend
cd frontend
npm install
npm run dev        # http://localhost:5173
```

## Variables de entorno

| Variable | Dónde | Descripción |
|---|---|---|
| `MYSQL_HOST`, `MYSQL_PORT`, `MYSQL_DATABASE`, `MYSQL_USER`, `MYSQL_PASSWORD` | Worker y API | Conexión a MySQL (clave vacía permitida solo en local) |
| `BANCO_MUNDIAL_URL` | Worker | URL base de la API del Banco Mundial |
| `EJECUTAR_UNA_VEZ` | Worker | `true`: corre una vez y cierra |
| `INTERVALO_HORAS` | Worker | Frecuencia entre corridas (por defecto 24) |
| `FRONTEND_URL` | API | Origen permitido por CORS; vacío = cualquiera (solo desarrollo) |
| `PORT` | API | Lo inyecta Render; en local cae a 5080 |
| `VITE_API_URL` | Frontend (build) | URL de la API |

Las credenciales reales nunca se versionan: `.env` y `.env.aiven` están en `.gitignore`.

## Despliegue

- **API**: Web Service en Render con el `Dockerfile` multi-stage del repo.
- **Frontend**: Static Site en Render (`npm run build`, directorio `dist`).
- **Base de datos**: MySQL gestionado en Aiven, conectado con SSL.

Render necesita una ruta que devuelva 200 para el health check; la raíz `/` devuelve 404 a propósito, por eso existen `/health` y `/salud`.

## Logging y manejo de errores

- **Serilog** a consola y a `logs/worker-YYYYMMDD.log` con rotación diaria. Los orígenes ruidosos (`System.Net.Http`, `Polly`) se bajan a `Warning`.
- **try/catch** en los puntos críticos: descarga HTTP, corrida ELT (queda registrada como `FALLIDA` con su mensaje en `corridas_auditoria`) y arranque de Worker y API.

## Challenges & Learnings

- **Dapper y records.** Los records posicionales exigen coincidencia exacta de tipos: un `SMALLINT` de MySQL llega como `Int16` y rompía la materialización de un DTO que pedía `int`. Los DTOs de lectura pasaron a ser clases con propiedades.
- **Validación de Polly.** El circuit breaker exige que su ventana de muestreo sea al menos el doble del timeout por intento; hubo que ajustar `SamplingDuration`.
- **Credenciales.** La contraseña de Aiven no sirve para el MySQL local, y una variable vieja cargada en la terminal producía un `Access denied` engañoso. Aprendizaje: verificar siempre qué valor llega realmente al proceso. En producción, los secretos van por variables de entorno, nunca en el repo.
- **Puerto en Render.** Render inyecta `PORT` en runtime; la API escucha en `0.0.0.0:{PORT}` y cae a 5080 en local.
- **Svelte 5.** `onclick` reemplaza a `on:click`, y las variables CSS declaradas en `:root` no alcanzan a estilos scoped; van en el contenedor raíz.
- **Plan gratuito de Render.** El servicio duerme tras 15 minutos; un monitor externo apuntando a `/health` (no a `/`) mantiene la demo despierta.

## Roadmap

Este es el primero de cuatro proyectos conectados:

1. **worldbank-elt** (este): ingesta, almacenamiento y API.
2. **Monitor de Salud**: lee `corridas_auditoria` y alerta por fallos consecutivos, datos desactualizados, caídas de filas, picos de nulos y tiempos anómalos.
3. **olist-data-quality**: motor de reglas de calidad de datos con severidad y muestras de registros con error.
4. **olist-pipeline**: pipeline analítico con modelo estrella (staging → intermedio → dimensional).

## Autor

**Juan Quiterio** · [@johnanerson0979-collab](https://github.com/johnanerson0979-collab)

Los datos provienen de la [API pública del Banco Mundial](https://datahelpdesk.worldbank.org/knowledgebase/topics/125589).
