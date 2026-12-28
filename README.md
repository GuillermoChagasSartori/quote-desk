# Quote Desk

A small sales tool for truck quotes: a seller builds a quote, large discounts wait for a manager, and approved quotes produce a proposal document.

**React + TypeScript · C# / ASP.NET Core 10 · PostgreSQL · AWS (CDK in C#)**

![Quote list with totals by status, and one quote awaiting approval](docs/screenshot.png)

> Portfolio project with fictional data. It runs locally and in CI. The AWS stack is generated and checked in CI but has not been deployed.

## Business rules

| Rule | Where it lives |
|---|---|
| Up to 5% discount is approved at once; above 5% needs a manager; above 15% is refused | `Domain/Quote.cs` |
| Prices are copied into the quote, so a catalogue change never alters an old quote | `QuoteItem` |
| Only drafts can be edited; a rejection needs a reason | `Domain/Quote.cs` |
| If two people edit the same quote, the second one gets a conflict instead of overwriting | `QuoteEndpoints.Change` |

## Run it

You need .NET 10, Node 22 and Docker.

```bash
docker compose up -d --wait          # PostgreSQL on port 5544
dotnet run --project api/QuoteDesk.Api   # API on http://localhost:5080, creates the tables
cd web && npm ci && npm run dev      # page on http://localhost:5173
```

No AWS account is needed: without a bucket configured, proposals are saved in a local folder.

## Test it

```bash
dotnet test                 # rules + the real API against the real PostgreSQL
cd web && npm test          # the page, with a fake API
```

The S3 test runs when `S3_ENDPOINT` points to an emulator, as CI does with [Moto](https://github.com/getmoto/moto); otherwise it is skipped.

## API

| Method and path | What it does |
|---|---|
| `GET /api/models` | Truck catalogue |
| `GET /api/quotes?status=Draft&page=1` | List, 20 per page |
| `GET /api/quotes/{id}` | One quote |
| `POST /api/quotes` | Create a draft |
| `PUT /api/quotes/{id}` | Edit a draft |
| `POST /api/quotes/{id}/submit`, `/approve`, `/reject` | Change the status |
| `GET /api/quotes/{id}/proposal` | Proposal of an approved quote |
| `GET /api/reports/by-status` | Count and total per status |

Changes send the `version` they were based on. Errors follow the Problem Details format: `409` means someone else saved first, and `422` means a business rule was broken, with the reason in `detail`.

## AWS design

```mermaid
flowchart LR
  B[Browser] --> CF[CloudFront]
  CF --> S[(S3: page)]
  CF -->|/api| LB[Private load balancer]
  LB --> F[Fargate: API]
  F --> DB[(RDS PostgreSQL)]
  F --> D[(S3: proposals)]
  F --> L[CloudWatch logs and alarm]
```

The API reads the database password from Secrets Manager and reaches S3 through its IAM role, so no key is stored in the code. Steps and costs to consider are in [docs/deploy.md](docs/deploy.md).

## Known limits

- **No sign-in.** Anyone who can open the page can act as a manager. A real version needs an identity provider and a manager role checked in the API. Do not expose it with real data before that.
- One region and one database instance: a failure there stops the system.

The reasons behind the main choices, and what was left out, are in [docs/decisions.md](docs/decisions.md).
