# InvoiceFlow

**Work in progress** · C# · ASP.NET Core · EF Core · PostgreSQL · Docker · MuleSoft

InvoiceFlow gestisce le fatture ricevute dai fornitori. L’API registra ogni fattura una sola volta, controlla i passaggi tra gli stati e conserva chi ha preso la decisione di approvarla o rifiutarla.

[Avvio con Docker Compose](#avvio-con-docker-compose) · [Richieste HTTP](src/Invoices.Api/Invoices.Api.http) · [Regole di dominio](src/Invoices.Domain/Invoice.cs) · [Test delle transizioni](tests/Invoices.Domain.Tests/InvoiceStateMachineTests.cs)

## Stato del progetto

| Area | Stato | Funzionalità |
| --- | --- | --- |
| API .NET | Implementata | Gestione fornitori, registrazione delle fatture, filtri per stato e partita IVA, paginazione. |
| Dominio e persistenza | Implementati | Transizioni di stato, validazione degli importi e vincolo di unicità su fornitore e numero fattura in PostgreSQL. |
| Gestione delle richieste | Implementata | Autenticazione con API key, errori in formato Problem Details, identificativo di correlazione e controlli di disponibilità. |
| Ambiente e test | Configurati | Docker Compose, documentazione OpenAPI con Scalar, test xUnit di dominio e integrazione HTTP. GitHub Actions compila la soluzione, esegue i test e costruisce l’immagine Docker. |
| MuleSoft | G7 verificata, G8 da iniziare | Il primo flusso DataWeave prepara la richiesta, invia la fattura a `POST /api/invoices` e restituisce identificativo e stato `Received`. La persistenza in PostgreSQL è stata verificata con una fattura fittizia. |
| Automazione | Pianificata | Estrazione dei dati dai PDF con UiPath, approvazione in base all’importo, notifiche e accesso tramite MCP. |

## Ciclo di una fattura

Una fattura appena registrata può passare direttamente all’approvazione oppure attendere una decisione. Solo una fattura approvata può essere contrassegnata come pagata.

```mermaid
stateDiagram-v2
    [*] --> Received
    Received --> PendingApproval: submit
    Received --> Approved: approve
    PendingApproval --> Approved: approve
    PendingApproval --> Rejected: reject
    Approved --> Paid: pay
    Rejected --> [*]
    Paid --> [*]
```

Le [regole di dominio](src/Invoices.Domain/Invoice.cs) controllano le transizioni. Per il rifiuto serve una motivazione. L’API restituisce `409 Conflict` se la transizione richiesta è incompatibile con lo stato corrente.

### Prova il flusso

Dopo l’[avvio con Docker Compose](#avvio-con-docker-compose), apri [Scalar](http://localhost:8080/scalar) o usa le [richieste di esempio](src/Invoices.Api/Invoices.Api.http).

1. Crea un fornitore con `POST /api/suppliers` e registra una fattura con `POST /api/invoices`.
2. Invia di nuovo la stessa fattura. La risposta `409 Conflict` contiene `existingInvoiceId` per recuperare la registrazione esistente.
3. Usa l’ID della fattura per chiamare, in ordine, `POST /api/invoices/{id}/submit`, `/approve` e `/pay` sullo stesso percorso di base.
4. Filtra l’elenco con `GET /api/invoices?status=Paid` per verificare il risultato.

## Integrazioni previste

L’obiettivo è automatizzare il percorso dal PDF alla decisione di pagamento. Il backend .NET rimane responsabile della coerenza dei dati. MuleSoft coordinerà i diversi canali di ingresso.

- **UiPath** raccoglierà i PDF in una coda di Orchestrator ed estrarrà partita IVA, numero, data e importo. Il robot distinguerà i dati mancanti dagli errori tecnici per decidere quando ritentare.
- **MuleSoft** estenderà il flusso di normalizzazione e registrazione già verificato con la soglia di approvazione e le notifiche per le fatture che richiedono una verifica manuale.
- **MCP** permetterà a un assistente di interrogare le fatture in attesa attraverso la stessa API di processo.

[Architettura](docs/architettura.md) · [Contratti API](docs/api.md) · [Piano di lavoro](docs/piano.md) · [Decisioni architetturali](docs/adr/)

## Struttura del repository

```text
invoiceflow/
├── src/
│   ├── Invoices.Domain/       regole pure: fattura, stati, transizioni valide (nessuna dipendenza)
│   └── Invoices.Api/          Web API: endpoint, database, configurazione
├── tests/
│   ├── Invoices.Api.Tests/    test d'integrazione HTTP
│   └── Invoices.Domain.Tests/ unit test, veloci
├── docs/                      architettura, API, piano, ADR
├── InvoiceFlow.slnx           soluzione .NET
├── global.json                versione minima dell'SDK e runner dei test
├── Directory.Build.props      impostazioni comuni a tutti i progetti
└── Directory.Packages.props   versioni dei pacchetti NuGet, in un solo posto
```

La cartella `mule/invoice-process-api/` contiene il primo flusso di integrazione. Le cartelle `uipath/` e `samples/` sono previste nelle fasi successive.

## Avvio

Per provare l’intero backend con PostgreSQL e Adminer, segui la procedura [Docker Compose](#avvio-con-docker-compose). Per compilare e avviare l’API dall’IDE usa .NET SDK 10 o superiore con Docker Desktop avviato.

### Avvio con .NET

Configura la connessione PostgreSQL in `ConnectionStrings:Invoices` con `dotnet user-secrets` per il progetto `src/Invoices.Api`. Su un database di sviluppo vuoto, abilita `Database:ApplyMigrationsOnStartup` per applicare le migrazioni all’avvio.

```powershell
dotnet build InvoiceFlow.slnx
dotnet test --solution InvoiceFlow.slnx
dotnet run --project src/Invoices.Api
```

L'API risponde su `http://localhost:5080`; `src/Invoices.Api/Invoices.Api.http` contiene richieste di prova da lanciare dall'IDE.

Per chiamare i percorsi `/api/*`, configura una chiave per lo sviluppo con `dotnet user-secrets set "Authentication:ApiKey" "<chiave>" --project src/Invoices.Api`. In Scalar inserisci la stessa chiave nella sezione di autenticazione. Per le richieste `.http`, imposta `Authentication__ApiKey` nell'ambiente da cui avvii l'IDE.

### Avvio con Docker Compose

Al primo avvio, copia `.env.example` in `.env` e compila `POSTGRES_PASSWORD` e `INVOICES_API_KEY` con i tuoi valori per lo sviluppo. Poi, dalla radice del repository:

```powershell
docker compose up -d --build
```

- **Scalar** su [localhost:8080/scalar](http://localhost:8080/scalar). Nella sezione di autenticazione usa il valore di `INVOICES_API_KEY`.
- **Adminer** su [localhost:8082](http://localhost:8082). Scegli PostgreSQL, server `db`, utente e database `invoiceflow`, e la password `POSTGRES_PASSWORD`.
- **PostgreSQL** su `localhost:5433` per i client avviati sul PC. I dati sono salvati nel volume `postgres-data`.

Compose aspetta che PostgreSQL accetti connessioni. L'API applica le migration prima di mettersi in ascolto. `docker compose down` ferma i servizi e conserva il volume.

Per riavviare l'ambiente di sviluppo già creato, avvia Docker Desktop, poi PostgreSQL e verifica che sia `healthy`.

```powershell
docker start invoiceflow-db-1
docker ps --filter "name=invoiceflow-db-1" --format "{{.Names}} {{.Status}}"
```

Successivamente avvia l'API e verifica che `/health/ready` restituisca `200`.

```powershell
docker start invoiceflow-api-1
(Invoke-WebRequest -UseBasicParsing http://127.0.0.1:8080/health/ready).StatusCode
```

### Avvio locale di Mule

Il runtime Mule e il JDK 17 sono quelli installati con Anypoint Code Builder. Dalla radice del repository:

```powershell
cd mule/invoice-process-api
.\scripts\Build-MuleDev.ps1
.\scripts\Start-MuleDev.ps1
```

`Build-MuleDev.ps1` trova Java e Maven locali ed esegue `mvn -o package -DskipTests`. `Start-MuleDev.ps1` carica il `.jar` appena costruito nel runtime e usa la configurazione riservata di sviluppo predisposta dall'utente. Il listener Mule è su `127.0.0.1:8081`. Dopo `DEPLOYED`, le richieste di prova si inviano da un secondo terminale. Lo switch `-TestBackend` era dedicato alla simulazione G6 e oggi invierebbe un POST reale con un numero preimpostato: per G7 e successive avviare lo script senza tale switch.

La prova G7 invia il [JSON del robot](docs/api.md#input-dal-robot-prima-della-normalizzazione-dataweave) a `POST http://127.0.0.1:8081/api/v1/invoices` con un fornitore fittizio esistente e un numero di fattura univoco. La verifica della persistenza cerca nel database l'ID restituito da Mule.

### Note per lo sviluppo

- **Pacchetti NuGet**: `dotnet add src/Invoices.Api package <Nome>`. Le versioni stanno in `Directory.Packages.props`; nei `.csproj` non si scrive `Version=` (darebbe l'errore `NU1008`).
- **Test**: xUnit v3 sulla Microsoft.Testing.Platform (attivata in `global.json`). Un progetto di test senza test fa uscire `dotnet test` con codice 8 e fa fallire la CI: si crea insieme al primo test.
- **Stile**: le regole di `.editorconfig` con severità `warning` sono controllate anche in build; in CI ogni warning è un errore.
- **Segreti**: in sviluppo con `dotnet user-secrets`, in Docker nel file `.env` (mai committato; `.env.example` mostra le variabili).
