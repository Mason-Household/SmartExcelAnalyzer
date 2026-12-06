# 📊 Smart Excel Analyzer

- [![Smart Excel Analyzer LLM CI/CD Workflow](https://github.com/cwmasonRollTide/SmartExcelAnalyzer/actions/workflows/llm-workflow.yml/badge.svg?branch=main)](https://github.com/cwmasonRollTide/SmartExcelAnalyzer/actions/workflows/llm-workflow.yml)

- [![Smart Excel Analyzer Frontend CI/CD Workflow](https://github.com/cwmasonRollTide/SmartExcelAnalyzer/actions/workflows/frontend-workflow.yml/badge.svg?branch=main)](https://github.com/cwmasonRollTide/SmartExcelAnalyzer/actions/workflows/frontend-workflow.yml)

- [![Smart Excel Analyzer .NET Backend CI/CID Workflow](https://github.com/cwmasonRollTide/SmartExcelAnalyzer/actions/workflows/backend-workflow.yml/badge.svg)](https://github.com/cwmasonRollTide/SmartExcelAnalyzer/actions/workflows/backend-workflow.yml)

  *These workflows will trigger if the respective project is changed and a pull request is created or I push directly to main. If I edit a markdown file, .env file, or .yml file, all three workflows trigger* 

----------------------------------------------------------------------------------------------------------------

<details open>
<summary><h2>📋 Table of Contents</h2></summary>

- [Smart Excel Analyzer](#-smart-excel-analyzer)
  - [Table of Contents](#-table-of-contents)
  - [Introduction](#introduction)
  - [Features](#features)
    - [Detailed Features](#detailed-features)
  - [Tech Stack](#️-tech-stack)
  - [Architecture](#-architecture)
  - [Setup and Installation](#-setup-and-installation)
  - [Usage](#usage)
  - [API Documentation](#api-documentation)
  - [Full Workflow Example](#-full-workflow-example)
    - [1. Upload Excel File](#1-upload-excel-file)
    - [2. Get the Status of an Upload](#2-get-the-status-of-an-upload)
    - [3. Ask a Question](#3-ask-a-question)
  - [Development](#-development)
    - [Backend Setup](#backend-setup)
      - [Windows PowerShell](#be-setup-🖥️-windows-powershell)
      - [macOS](#be-setup-🍎-macos)
      - [Linux](#be-setup-🐧-linux)
    - [Frontend Setup](#frontend-setup)
      - [Windows PowerShell](#fe-setup-🖥️-windows-powershell)
      - [macOS](#fe-setup-🍎-macos)
      - [Linux](#fe-setup-🐧-linux)
    - [LLM Services Setup](#llm-services-setup)
      - [Windows PowerShell](#llm-setup-🖥️-windows-powershell)
      - [macOS](#llm-setup-🍎-macos)
      - [Linux](#llm-setup-🐧-linux)
    - [Run the whole project with docker compose](#run-the-whole-project-with-docker-compose)
  - [Answer model (Ollama)](#-answer-model-ollama)
  - [Sign-in (Amazon Cognito)](#-sign-in-amazon-cognito)
  - [Per-user document isolation](#-per-user-document-isolation)
  - [Docker](#-docker)
  - [Testing](#-testing)
  - [Contact](#-contact)

</details>

----------------------------------------------------------------------------------------------------------------

## Introduction

Smart Excel Analyzer is an advanced tool designed to process, analyze, and query Excel files using state-of-the-art Language Model (LLM) technology and vector database capabilities.

This project aims to transform the way users interact with spreadsheet data by providing intelligent, natural language querying and deep data insights.

## Features

| Feature                           | Description                                                                |
|-----------------------------------|----------------------------------------------------------------------------|
| **Excel File Upload**             | Seamlessly upload Excel files for processing and analysis                  |
| **Natural Language Querying**     | Ask questions about your data in plain English                             |
| **Intelligent Data Analysis**     | Leverage LLM technology to extract insights from your Excel data           |
| **Local Data Analysis**           | This does not require outside internet access or third-party intervention  |
| **Vector Database Integration**   | Utilize Qdrant for efficient similarity search and data retrieval          |
| **Scalable Architecture**         | Designed to handle large datasets with distributed LLM services            |
| **Real-time Processing**          | Get quick responses to your queries with optimized data processing         |

### Detailed Features

- **Excel File Upload**:
  - Easily upload Excel files through the web interface.

  - Supports large files with efficient processing.

- **Natural Language Querying**:
  - Use natural language to ask questions about your data.

  - Example: "What are the total sales for Q1 2024?"

- **Intelligent Data Analysis**:
  - Extract insights using advanced LLM technology.

  - Provides summaries, trends, and anomalies in your data.

- **Local Data Analysis**:
  - Ensures data privacy by not requiring internet access.

  - All processing is done locally on your machine.

- **Vector Database Integration**:
  - Uses Qdrant for fast and efficient data retrieval.

  - Supports similarity search for complex queries.

- **Scalable Architecture**:
  - Handles large datasets with ease.

  - Uses distributed services for better performance.

- **Real-time Processing**:
  - Provides instant responses to queries.
  
  - Optimized for quick data processing.

## ⚙️ Tech Stack

- **Backend**:
  - ![C#](https://img.shields.io/badge/CSharp-239120?style=for-the-badge&logo=c-sharp&logoColor=white) [C# 12](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-12)
  - ![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-512BD4?style=for-the-badge&logo=.net&logoColor=white) [ASP.NET Core 8.0](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)

- **Frontend**:
  - ![React](https://img.shields.io/badge/React-20232A?style=for-the-badge&logo=react&logoColor=61DAFB) [React with TypeScript](https://react.dev/learn/typescript)
  - ![Vite](https://img.shields.io/badge/Vite-646CFF?style=for-the-badge&logo=vite&logoColor=white) [Vite for build tooling](https://vite.dev/)

- **Database**:
  - ![Qdrant](https://img.shields.io/badge/Qdrant-F24E1E?style=for-the-badge&logo=vector&logoColor=white) [Qdrant Vector Database](https://try.qdrant.tech/high-performance-vector-search?utm_source=google&utm_medium=cpc&utm_campaign=21518712216&utm_content=163351119817&utm_term=qdrant%20vector%20database&hsa_acc=6907203950&hsa_cam=21518712216&hsa_grp=163351119817&hsa_ad=707722911577&hsa_src=g&hsa_tgt=kwd-2240456171437&hsa_kw=qdrant%20vector%20database&hsa_mt=e&hsa_net=adwords&hsa_ver=3&gad_source=1&gclid=CjwKCAjw1NK4BhAwEiwAVUHPUDZxy5-yERXvEGdq-Q58x1xzDrpdB3rj1norGq_P6JDlU9vI3yXnyhoCTIoQAvD_BwE)
  - ![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?style=for-the-badge&logo=postgresql&logoColor=white) [PostgreSQL](https://www.postgresql.org/) (who owns each document)

- **LLM Services**:
  - ![PyTorch](https://img.shields.io/badge/PyTorch-EE4C2C?style=for-the-badge&logo=pytorch&logoColor=white) [PyTorch](https://pytorch.org/)
  - ![Hugging Face](https://img.shields.io/badge/Hugging_Face-FFDA4E?style=for-the-badge&logo=huggingface&logoColor=white) [Hugging Face Transformers](https://huggingface.co/docs/transformers/en/index)
  - ![Ollama](https://img.shields.io/badge/Ollama-000000?style=for-the-badge&logo=ollama&logoColor=white) [Ollama for the local answer model](https://ollama.com)

- **Containerization**:
  - ![Docker](https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white) [Docker](https://app.docker.com/)
  - ![Docker Compose](https://img.shields.io/badge/Docker_Compose-2496ED?style=for-the-badge&logo=docker&logoColor=white) [Docker Compose](https://docs.docker.com/compose/)

- **API Documentation**:
  - ![Swagger](https://img.shields.io/badge/Swagger-85EA2D?style=for-the-badge&logo=swagger&logoColor=white) [Swagger / OpenAPI](https://swagger.io/docs/)

- **Testing**:
  - ![xUnit](https://img.shields.io/badge/xUnit-5C2D91?style=for-the-badge&logo=xunit&logoColor=white) [xUnit](https://xunit.net/)
  - ![Moq](https://img.shields.io/badge/Moq-FF6F00?style=for-the-badge&logo=moq&logoColor=white) [Moq](https://github.com/devlooped/moq)
  - ![FluentAssertions](https://img.shields.io/badge/Fluent_Assertions-D2B48C?style=for-the-badge&logo=fluentassertions&logoColor=white) [FluentAssertions](https://github.com/fluentassertions/fluentassertions)

- **Other Libraries**:
  - ![FluentValidation](https://img.shields.io/badge/FluentValidation-00C853?style=for-the-badge&logo=fluentvalidation&logoColor=white) [FluentValidation for request validation](https://github.com/FluentValidation/FluentValidation)
  - ![ExcelDataReader](https://img.shields.io/badge/ExcelDataReader-1D76DB?style=for-the-badge&logo=excel&logoColor=white) [ExcelDataReader for Fast Excel Data Loading](https://github.com/ExcelDataReader/ExcelDataReader)
  - ![MediatR](https://img.shields.io/badge/MediatR-FF6F00?style=for-the-badge&logo=mediatR&logoColor=white) [MediatR for CQRS pattern](https://github.com/jbogard/MediatR) **Only choice in my opinion**
  
## 🏢 Architecture

The Smart Excel Analyzer follows a microservices architecture:

1. **Frontend Service**:
   - React application for user interaction.

2. **Backend Service**:
   - ASP.NET Core API handling business logic and orchestration.

3. **LLM Services**:
   - Multiple instances of Python-based services for natural language processing and embedding generation.

4. **Vector Database**:
   - Qdrant for storing and querying vector embeddings.

The application uses a CQRS (Command Query Responsibility Segregation) pattern with MediatR for efficient request handling.

--------------------------------------------------------------------------------------

<details open>
<summary><h2>🏠 Setup and Installation</h2></summary>

1. **Clone the repository**:

    ```bash
    git clone https://github.com/cwmasonRollTide/SmartExcelAnalyzer
    cd SmartExcelAnalyzer
    ```

2. **Ensure Docker and Docker Compose are installed on your system**:

    ```powershell
    # Download Docker Desktop Installer
    Invoke-WebRequest -Uri "https://desktop.docker.com/win/stable/Docker%20Desktop%20Installer.exe" -OutFile "DockerDesktopInstaller.exe"

    # Run the installer
    Start-Process -FilePath ".\DockerDesktopInstaller.exe" -Wait
    ```

3. **Build and run the Docker containers**:

    ```bash
    docker compose up --build -d
    ```

4. **Access the frontend application** at [http://localhost:3000](http://localhost:3000).

5. **Access the backend API directly** at [http://localhost:5000/swagger](http://localhost:5000/swagger).

## Usage

1. **Sign in.** Every user has their own account; see [Sign-in](#-sign-in-amazon-cognito). Locally you can sign in as any username.

2. **Upload an Excel file** through the web interface.

3. **Wait for the file to be processed and indexed**.

4. **Use the query interface** to ask questions about your data, life in general, the nature of the universe, or just about your day.

5. **View the results and insights** if you specify a number of rows, you will be given the option to save the results to a new excel file. Otherwise it will just try to answer your question.

## API Documentation

API documentation is available via Swagger UI in Development. After starting the backend service, navigate to:
[http://localhost:5000/swagger](http://localhost:5000/swagger)

Every `/api` endpoint requires a sign-in token: send `Authorization: Bearer <access token>`. In Swagger, click **Authorize** and paste a token. To get one locally, sign in to the app and copy the token from the browser's session storage (`oidc.user:...` → `access_token`).

</details>

--------------------------------------------------------------------------------------

<details open>
<summary><h2>🌊 Full Workflow Example</h2></summary>

### 1. Upload Excel File

  **Request:**

  ```http
  POST /api/analysis/upload
  Authorization: Bearer <access token>
  Content-Type: multipart/form-data
  ```

  **Response:** the server makes a random document id. Progress arrives on the `/progressHub` SignalR connection, sent only to you.

  ```json
  {
    "filename": "sales.xlsx",
    "documentId": "3f2a9c1e-5b7d-4e8a-9c21-7d4e5f6a8b90"
  }
  ```

### 2. Ask a Question

**Request:**

  ```http
  POST /api/analysis/query
  Authorization: Bearer <access token>
  Content-Type: application/json

  {
    "query": "What are the total sales for Q1 2024?",
    "documentId": "3f2a9c1e-5b7d-4e8a-9c21-7d4e5f6a8b90"
  }
  ```

**Response:** `404 Not Found` if the document isn't yours (or doesn't exist); otherwise:

  ```csharp
  {
    DocumentId: "3f2a9c1e-5b7d-4e8a-9c21-7d4e5f6a8b90",
    Question: "What are the total sales for Q1 2024?",
    Answer: "one... BILLION dollars, Dr. Eveel.",
    RelevantRows: [{}]
  }
  ```

### 3. List and Delete Your Documents

  ```http
  GET /api/analysis/documents
  Authorization: Bearer <access token>
  ```

  Returns only your documents, newest first:

  ```json
  [
    {
      "id": "3f2a9c1e-5b7d-4e8a-9c21-7d4e5f6a8b90",
      "fileName": "sales.xlsx",
      "rowCount": 1250,
      "createdAt": "2026-12-05T23:24:39.868664+00:00"
    }
  ]
  ```

  ```http
  DELETE /api/analysis/documents/3f2a9c1e-5b7d-4e8a-9c21-7d4e5f6a8b90
  Authorization: Bearer <access token>
  ```

  `204 No Content` once its rows are gone; `404 Not Found` if it isn't yours (or doesn't exist).

</details>

--------------------------------------------------------------------------------------

<details open>
<summary><h2>🚀 Development</h2></summary>

## Backend Setup

- ### BE-Setup-🖥️-Windows-PowerShell

    ```powershell
    # Install .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0
    cd Backend
    dotnet restore
    ```

- #### BE-Setup-🍎-macOS

  ```bash
  # Install .NET 8 SDK
  brew install dotnet@8

  cd Backend
  dotnet restore
  ```

- #### BE-Setup-🐧-Linux

  ```bash
  # Install .NET 8 SDK (Ubuntu/Debian)
  wget https://packages.microsoft.com/config/ubuntu/20.04/packages-microsoft-prod.deb -O packages-microsoft-prod.deb
  sudo dpkg -i packages-microsoft-prod.deb
  sudo apt-get update
  sudo apt-get install -y dotnet-sdk-8.0

  cd Backend
  dotnet restore
  ```

  Running the backend outside Docker also needs Qdrant and Postgres on this machine: `docker compose -f docker-compose.yml -f docker-compose.postgres-port.yml up -d qdrant postgres`. The defaults in `appsettings.json` point at both on `localhost`. If port 5432 is taken or reserved (common on Windows), set `POSTGRES_PORT=15432` first and set `ConnectionStrings__Documents` to use `Port=15432`.

## Frontend Setup

- ### FE-Setup-🖥️-Windows-PowerShell

  ```powershell
  # Install Node.js 24 (22.18+ works) from https://nodejs.org/
  cd Frontend
  npm install
  npm run dev
  ```

- ### FE-Setup-🍎-macOS

  ```bash
  # Install Node.js 24 (22.18+ works)
  brew install node@24

  cd Frontend
  npm install
  npm run dev
  ```

- ### FE-Setup-🐧-Linux

  ```bash
  # Install Node.js 24 (Ubuntu/Debian; 22.18+ works)
  curl -fsSL https://deb.nodesource.com/setup_24.x | sudo -E bash -
  sudo apt-get install -y nodejs

  cd Frontend
  npm install
  npm run dev
  ```

## LLM Services Setup

- ### LLM-Setup-🖥️-Windows-PowerShell

  ```powershell
  # Install Python 3.12 (3.11+ works) from https://www.python.org/downloads/
  cd LLM
  python -m venv venv
  .\venv\Scripts\Activate.ps1
  pip install -r requirements.txt
  ```

- ### LLM-Setup-🍎-macOS

  ```bash
  # Install Python 3.12 (3.11+ works)
  brew install python@3.12

  cd LLM
  python3.12 -m venv venv
  source venv/bin/activate
  pip install -r requirements.txt
  ```

- ### LLM-Setup-🐧-Linux

  ```bash
  # Install Python 3.12 (Ubuntu/Debian; 3.11+ works)
  sudo apt-get update
  sudo apt-get install -y python3.12 python3.12-venv python3-pip

  cd LLM
  python3.12 -m venv venv
  source venv/bin/activate
  pip install -r requirements.txt
  ```

## 🎼 Run the Whole Project With [Docker Compose](https://docs.docker.com/compose/)

  Optional: copy `.env.example` to `.env` for Compose. For the LLM service outside Docker, export the values from `LLM/.env.example` into the process environment before starting Python and adjust `QDRANT_HOST` for your host; `main.py` does not load `.env` automatically. `.env` files are git-ignored; never commit real keys.

  1. Start the Docker Compose Process:
  
      ```powershell
      cd SmartExcelAnalyzer
      ```

      ```powershell
      docker compose up --build -d
      ```

      With an NVIDIA GPU, add the GPU file so answers run on the graphics card (see [Answer model](#-answer-model-ollama)):

      ```powershell
      docker compose -f docker-compose.yml -f docker-compose.override.yml -f docker-compose.gpu.yml up --build -d
      ```

      The first start downloads the AI models (about 10 GB with the default answer model), so the backend waits until `llm-service` reports healthy. Check progress with `docker compose ps`, `docker logs -f ollama-pull` or `docker logs llm-service`.

  2. Scale up the llm-service:

      ```powershell
      docker compose up --scale llm-service=3 -d
      ```
  
  3. Access the frontend application at <http://localhost:81> and click **Sign in**. Compose runs a local mock sign-in server, so type any username (for example `alice`) and submit; no AWS account is needed. Swagger is at <http://localhost:81/swagger> (local compose runs the backend in Development; Swagger is off in other environments).

  4. Tear down the docker compose network with command:

      ```powershell
      docker compose down
      ```

      Add `-v` to also delete the stored data and downloaded models; the next start downloads the models again.

</details>

## 🧠 Answer model (Ollama)

Counts, totals and other exact figures are computed with pandas. Every other question is answered by a chat model that [Ollama](https://ollama.com) runs in the `ollama` container. Sheets of up to 300 rows are sent to the model whole, so questions such as "which project is due first?" see every row; larger sheets send the rows most similar to the question.

| Setting (in `.env`) | Default | What it does |
| --- | --- | --- |
| `ANSWER_MODEL` | `gemma4:12b` | Ollama model that writes answers. Downloaded once by `ollama-pull` into the `ollama_models` volume. Set it to an empty value (`ANSWER_MODEL=`) to use the old flan-t5 model instead. |

Picking a model:

| Model | Download | Good for |
| --- | --- | --- |
| `gemma4:12b` (default) | ~10 GB | 16 GB NVIDIA GPU (for example an RTX 4070 Ti Super) |
| `gemma4:26b` | ~17 GB | 24 GB GPUs; stronger reasoning |
| `gemma4:e4b` | small | No GPU. Runs on the CPU, slower |

**Using an NVIDIA GPU.** Start compose with `docker-compose.gpu.yml` as shown in [Run the whole project](#-run-the-whole-project-with-docker-compose). On Windows this needs Docker Desktop with the WSL 2 backend and a current NVIDIA driver; on Linux, the NVIDIA Container Toolkit. Check that the GPU is in use with `docker exec ollama nvidia-smi` or `docker exec ollama ollama ps` (the PROCESSOR column should say GPU). Without the GPU file the model runs on the CPU, which works but is much slower.

The first question after a start loads the model into memory, so it can take up to a minute; later questions are quick.

## 🔐 Sign-in (Amazon Cognito)

Every API call and the upload-progress connection require a signed-in user. Sign-in uses standard OpenID Connect, so the same code works with two issuers:

| Where | Issuer | Accounts |
| --- | --- | --- |
| `docker compose` (default) | Local mock server ([mock-oauth2-server](https://github.com/navikt/mock-oauth2-server)) on <http://localhost:8090> | Any username you type; nothing to set up |
| AWS | Amazon Cognito user pool | Real accounts with email sign-in |

The backend takes the user's id from the token's `sub` claim and never from the request. Upload progress is sent only to that user. The backend also rejects tokens from any other issuer or app client.

### Testing two users locally

Open <http://localhost:81> in a normal window and sign in as `alice`, then in a private window sign in as `bob`. Each window only sees its own documents and upload progress. Bob asking about Alice's document id gets `404 Not Found`.

## 🔒 Per-user document isolation

One user can never get an answer from another user's spreadsheet. The AI only sees rows the server hands it, so isolation is enforced where rows are read:

- **Every stored row is stamped with its owner.** Uploads write the signed-in user's id (`user_id`) next to the `document_id` on every row and summary in Qdrant. `user_id` has a [tenant index](https://qdrant.tech/documentation/manage-data/multitenancy/), created at startup.
- **Every read filters on both.** Each search, scroll and count in the backend and the LLM service requires `user_id` and `document_id` to match. There is no read path without a user id; both services refuse the call.
- **The user id comes only from the sign-in token.** The backend sets it from the token's `sub` claim and ignores any user id in a request. The LLM service is not reachable from outside Docker; only the backend calls it.
- **Ownership is checked first.** A question about a document the user doesn't own returns `404 Not Found` before any search or model call, the same as for a document that doesn't exist.
- **Document ids are random**, made by the server, so they can't be guessed.
- **Who owns what is recorded in Postgres.** Each upload adds a row (`id`, `user_id`, `file_name`, `row_count`, `created_at`) to the `documents` table, and every question, list and delete checks it first. The backend creates the table on startup (EF Core migrations in `Backend/Persistence/Migrations`). Deleting a document removes its rows from Qdrant, then its record.

Documents uploaded before this change have no owner record, so they don't appear in your list and nobody can query them. Upload them again.

**Proving it.** The *Cross-user isolation tests* workflow runs on every PR against a real Qdrant and a real Postgres. User A uploads a sheet with a unique marker; user B, holding A's document id, can't ask about it, see it in a list, or delete it, through the backend or the LLM service. To run them locally:

```bash
docker compose -f docker-compose.yml -f docker-compose.postgres-port.yml up -d qdrant postgres
cd Backend && QDRANT_TEST_HOST=localhost QDRANT_TEST_API_KEY=local-1234567890abcdef \
  POSTGRES_TEST_CONNECTION="Host=localhost;Database=smartexcel;Username=smartexcel;Password=local-dev-password" \
  dotnet test --filter "Category=Isolation|FullyQualifiedName~DocumentStoreTests"
cd LLM && QDRANT_URL=http://localhost:6333 QDRANT_API_KEY=local-1234567890abcdef python -m pytest test_isolation.py
```

Compose publishes Qdrant (ports 6333 and 6334) on `localhost` only. Postgres isn't published unless you add `docker-compose.postgres-port.yml`, which publishes it on `localhost:${POSTGRES_PORT:-5432}`; on Windows, if you see `bind: An attempt was made to access a socket in a way forbidden`, port 5432 is reserved or in use, so set `POSTGRES_PORT=15432` (PowerShell: `$env:POSTGRES_PORT=15432`) and use `Port=15432` in `POSTGRES_TEST_CONNECTION`. Qdrant requires its API key on every request; the local Postgres password is `local-dev-password`, for local use only. The backend reads the Postgres connection from `ConnectionStrings__Documents`.

### Using a real Cognito user pool

1. In the AWS console, create a Cognito **user pool** (Essentials tier) with email sign-in.
2. Add an **app client** of type *public client* (no client secret) with the authorization code grant and the scopes `openid`, `email`, `profile`.
3. Set the app client's **allowed callback URLs** and **allowed sign-out URLs** to `http://localhost:81/` for local testing (Cognito allows `http://localhost`), plus your production URL later.
4. Create a **Cognito domain** for the managed login page.
5. Put these in `.env` next to `docker-compose.yml`, then run `docker compose up -d`:

    ```bash
    AUTH_AUTHORITY=https://cognito-idp.<region>.amazonaws.com/<user-pool-id>
    AUTH_METADATA_ADDRESS=https://cognito-idp.<region>.amazonaws.com/<user-pool-id>/.well-known/openid-configuration
    AUTH_CLIENT_ID=<app-client-id>
    AUTH_LOGOUT_URL=https://<your-cognito-domain>/logout
    ```

### Settings reference

| Backend (`appsettings.json` / env) | Frontend (Vite env) | Meaning |
| --- | --- | --- |
| `Auth:Authority` / `Auth__Authority` | `VITE_OIDC_AUTHORITY` | Token issuer URL as the browser sees it |
| `Auth:MetadataAddress` / `Auth__MetadataAddress` | n/a | Optional: where the backend fetches the issuer's keys, if it reaches the issuer by a different address |
| `Auth:ClientId` / `Auth__ClientId` | `VITE_OIDC_CLIENT_ID` | App client id; tokens for other clients are rejected |
| n/a | `VITE_OIDC_LOGOUT_URL` | Cognito only: `https://<domain>/logout` |

Running the backend with `dotnet run` uses `Backend/API/appsettings.json`, which points at the mock server on <http://localhost:8090>. Start just that container with `docker compose up -d mock-oauth2`. The backend refuses to start if `Auth:Authority` or `Auth:ClientId` is missing.

## 🐳 Docker

- All of our docker images will be published to these docker hub container registries:

  - [Backend](https://hub.docker.com/repository/docker/fivemowner/smart-excel-analyzer-backend/general)

  - [Frontend](https://hub.docker.com/repository/docker/fivemowner/smart-excel-analyzer-frontend/general)

  - [LLM Service](https://hub.docker.com/repository/docker/fivemowner/smart-excel-analyzer-llm/general)

- This process is kicked off in these [GitHub Action Files](.github/workflows/)
  
## ✅ Testing

- Backend tests: Run dotnet test in the ./Backend/ directory. Tests that need a real Qdrant or Postgres are skipped unless `QDRANT_TEST_HOST` or `POSTGRES_TEST_CONNECTION` is set; see [Per-user document isolation](#-per-user-document-isolation).
  
- LLM service tests: `cd LLM && python -m pytest test_answering.py test_schemas.py test_isolation.py` (`test_isolation.py` needs `QDRANT_URL`).
  
- Frontend tests: Run npm test in the ./Frontend/ directory.
  
## 📧 Contact

- If you are having trouble using this utility, feel free to contact me! I will reply when I can.

- ✉️ Connor Mason - <connor.mason@fivemconsulting.com>

- 💻 [GitHub Repository](https://github.com/cwmasonRollTide/SmartExcelAnalyzer.git)
