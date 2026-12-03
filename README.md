# InvoiceFlow

Automazione del **ciclo passivo**: le fatture che un'azienda riceve dai fornitori vengono lette, controllate, registrate e mandate in approvazione senza lavoro manuale.

Il progetto usa quattro tecnologie, ognuna per il lavoro in cui è più forte:

| Tecnologia       | Ruolo in InvoiceFlow                                                                                                                                |
| ---------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- |
| **UiPath** (RPA) | Un robot legge le fatture PDF, che non hanno dati strutturati, e ne estrae i campi.                                                                 |
| **MuleSoft**     | Lo strato di integrazione: riceve le fatture, le normalizza, applica le regole di processo (soglia di approvazione, notifiche) e chiama il backend. |
| **ASP.NET Core** | Il backend: custodisce i dati in PostgreSQL e garantisce che restino coerenti (niente duplicati, solo cambi di stato validi).                       |
| **Docker**       | Impacchetta backend e database: l'ambiente si avvia con un comando, uguale su ogni macchina.                                                        |
|                  |                                                                                                                                                     |
|                  |                                                                                                                                                     |
|                  |                                                                                                                                                     |

In più, un **assistente AI** può chiedere quali fatture aspettano approvazione e approvarle, tramite il protocollo MCP.

## Come funziona

```mermaid
flowchart LR
    PDF[/"Fatture PDF"/] --> D["UiPath<br/>Dispatcher"]
    D --> Q[("Coda<br/>Orchestrator")]
    Q --> P["UiPath<br/>Performer"]
    P -->|HTTP| M["MuleSoft<br/>invoice-process-api"]
    XML[/"FatturaPA XML"/] -.->|extra| M
    AI["Assistente AI"] -->|MCP| M
    M -->|HTTP| A["ASP.NET Core<br/>Invoices.Api"]
    A --> DB[("PostgreSQL")]
```

Il percorso di una fattura PDF:

1. **Il Dispatcher** (robot UiPath) guarda la cartella in ingresso e, per ogni PDF, mette un elemento in una **coda** di Orchestrator. La coda è la "lista del lavoro da fare": se qualcosa va storto, il lavoro non si perde.
2. **Il Performer** (un secondo robot) prende un elemento alla volta dalla coda, apre il PDF, estrae partita IVA, numero, data e importo. Se manca un dato, la fattura viene scartata con un motivo (errore di business: inutile riprovare). Se invece c'è un problema tecnico, riprova più tardi.
3. **MuleSoft** riceve i dati grezzi del robot (`" it01234567890 "`, `"1.250,00"`), li normalizza con **DataWeave** (`"IT01234567890"`, `1250.00`) e li manda al backend.
4. **Il backend .NET** salva la fattura. Se esiste già (stessa partita IVA + stesso numero) risponde `409 Conflict`: è il database stesso a impedirlo, quindi nessun duplicato può passare.
5. **MuleSoft decide il percorso**: sotto i 5.000 € approva in automatico; sopra, mette la fattura in attesa e manda una notifica a chi deve approvare.
6. **L'assistente AI**, collegato a MuleSoft via MCP, può elencare le fatture in attesa e approvarne una. Passa da MuleSoft come tutti gli altri, quindi rispetta le stesse regole.

L'idea centrale si chiama **API-led connectivity**: robot e AI non parlano mai direttamente con il database o con il backend, ma con un'API di processo (MuleSoft). Così le regole stanno in un solo punto e il backend resta semplice.

Per i dettagli: [architettura](docs/architettura.md), [contratti delle API](docs/api.md), [piano di lavoro](docs/piano.md), [decisioni (ADR)](docs/adr/).

## Struttura del repository

```text
invoiceflow/
├── src/
│   ├── Invoices.Domain/       regole pure: fattura, stati, transizioni valide (nessuna dipendenza)
│   └── Invoices.Api/          Web API: endpoint, database, configurazione
├── tests/
│   ├── Invoices.Domain.Tests/ unit test, veloci
│   └── Invoices.Api.Tests/    test d'integrazione con PostgreSQL vero in container
├── docs/                      architettura, API, piano, ADR
├── InvoiceFlow.slnx           soluzione .NET
├── global.json                versione minima dell'SDK e runner dei test
├── Directory.Build.props      impostazioni comuni a tutti i progetti
└── Directory.Packages.props   versioni dei pacchetti NuGet, in un solo posto
```

Le cartelle `mule/`, `uipath/` e `samples/` si aggiungono quando si arriva a quelle fasi.

## Avvio

Requisiti: .NET SDK 10 o superiore, Docker Desktop avviato.

```powershell
dotnet build InvoiceFlow.slnx
dotnet test --solution InvoiceFlow.slnx
dotnet run --project src/Invoices.Api
```

L'API risponde su `http://localhost:5080`; `src/Invoices.Api/Invoices.Api.http` contiene richieste di prova da lanciare dall'IDE.

Con Docker (dalla fase 1, G4): `docker compose up -d --build`, poi `http://localhost:8080/scalar`.

### Note per lo sviluppo

- **Pacchetti NuGet**: `dotnet add src/Invoices.Api package <Nome>`. Le versioni stanno in `Directory.Packages.props`; nei `.csproj` non si scrive `Version=` (darebbe l'errore `NU1008`).
- **Test**: xUnit v3 sulla Microsoft.Testing.Platform (attivata in `global.json`). Un progetto di test ancora vuoto fa uscire `dotnet test` con codice 8: è normale.
- **Segreti**: in sviluppo con `dotnet user-secrets`, in Docker nel file `.env` (mai committato; `.env.example` mostra le variabili).
