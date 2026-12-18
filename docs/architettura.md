# Architettura

## Il problema

Un ufficio amministrativo riceve ogni mese centinaia di fatture fornitori. In Italia quelle dei fornitori italiani arrivano come **XML FatturaPA** dal Sistema di Interscambio (SdI) dell'Agenzia delle Entrate: dati già strutturati. Quelle dei fornitori esteri arrivano come **PDF** via email e oggi vengono ricopiate a mano. Le fatture da approvare girano per email.

Il risultato: errori di battitura, fatture registrate due volte, approvazioni dimenticate, nessuna visibilità su cosa è in attesa.

Per questo il robot (RPA) serve solo per i PDF. L'XML, che è già un dato strutturato, entra direttamente nello strato di integrazione: usare un robot dove esiste già un dato leggibile da una macchina sarebbe uno spreco.

**Obiettivi della demo**

- 10 PDF elaborati senza intervento manuale: 8 registrati, 2 scartati con un motivo leggibile.
- Una fattura inviata due volte, anche con un nome di file diverso, compare una volta sola nel database.
- Con il backend spento a metà elaborazione nessuna fattura si perde: il lavoro riprende quando torna su.
- Ogni fattura si rintraccia con un solo id, da Orchestrator ai log di .NET.

**Fuori ambito**: pagamenti reali, invio di fatture allo SdI, contabilità, interfaccia web, login degli utenti.

## Componenti

| Componente | Tecnologia | Responsabile di | Non si occupa di |
| --- | --- | --- | --- |
| `InvoiceDispatcher` | UiPath | Leggere la cartella e creare un elemento in coda per ogni file | Estrarre dati |
| `InvoicePerformer` | UiPath, REFramework | Estrarre i campi dal PDF, controllarne la forma, inviarli a MuleSoft, spostare il file | Decidere chi approva |
| `invoice-process-api` | MuleSoft, DataWeave | Normalizzare i dati, applicare le **regole di processo** (soglia, notifiche) | Salvare i dati |
| `Invoices.Api` | ASP.NET Core 10, EF Core | Salvare fornitori e fatture, garantire le **invarianti** (stati validi, nessun duplicato) | Sapere da dove arriva la fattura |
| PostgreSQL | Docker | Dati e vincolo di unicità | |
| Canale AI | MCP in MuleSoft | Tre strumenti: fatture in attesa, dettaglio, approvazione | Saltare le regole di MuleSoft |

**Dove sta ogni regola**

- "Una fattura approvata non torna in attesa": **invariante** di dominio, non cambia mai → `Invoices.Domain`.
- "Sopra 5.000 € serve un'approvazione": **regola di processo**, cambia da cliente a cliente → configurazione di MuleSoft.
- "Il PDF deve contenere una partita IVA": **controllo di forma** all'ingresso → robot, e di nuovo in .NET.

## Flusso di una fattura PDF (architettura obiettivo)

La [verifica G7](piano.md#punto-di-ripresa--g8) ha coperto il tratto dal POST a Mule alla creazione in PostgreSQL. La scelta della soglia, le transizioni e le notifiche sono previste da G8; il robot UiPath entra nelle fasi successive.

```mermaid
sequenceDiagram
    autonumber
    participant F as Cartella inbox
    participant D as Dispatcher
    participant Q as Coda Orchestrator
    participant P as Performer
    participant M as MuleSoft
    participant A as Invoices.Api
    participant DB as PostgreSQL

    D->>F: legge i PDF
    D->>Q: aggiunge un elemento (riferimento = hash del file)
    P->>Q: prende un elemento
    P->>P: estrae e controlla i campi
    P->>M: POST /api/v1/invoices (X-Correlation-Id)
    M->>M: DataWeave: mapping, normalizza data e importo
    M->>A: POST /api/invoices (X-Api-Key)
    A->>DB: INSERT (vincolo unico P.IVA + numero)
    A-->>M: 201 Created, stato Received
    alt importo <= soglia
        M->>A: POST /api/invoices/{id}/approve
    else importo > soglia
        M->>A: POST /api/invoices/{id}/submit
        M-->>M: notifica (webhook)
    end
    M-->>P: 201 + stato finale
    P->>F: sposta il file in processed/
```

## Gestione degli errori

Il comportamento descritto di seguito è l'obiettivo delle tappe G8 e G9 per l'integrazione MuleSoft.

Ogni tipo di errore ha **un solo** componente che decide se riprovare.

| Cosa succede | Il backend risponde | MuleSoft fa | Il robot fa |
| --- | --- | --- | --- |
| Campo mancante o non valido | 400 | Inoltra il 400 | **Errore di business**: non riprova, file in `failed/` |
| Fattura già registrata | 409 `duplicate-invoice` | Risponde con la fattura esistente (successo) | Successo |
| Cambio di stato non valido | 409 `invalid-state-transition` | Inoltra il 409 | Errore di business |
| Backend giù, timeout, 5xx | 5xx o niente | Riprova 3 volte con attesa crescente, poi 503 | **Errore di sistema**: riprova più tardi |
| API key sbagliata | 401 | Errore di configurazione, nessun retry | Errore di sistema |

Perché un duplicato è un successo: se il robot va in timeout ma la prima chiamata era andata a buon fine, il secondo tentativo riceve 409. Trattarlo come errore scarterebbe una fattura registrata correttamente. Controllare "esiste già?" prima di inserire non basta: due richieste contemporanee passerebbero entrambe il controllo. La garanzia vera è il vincolo di unicità nel database.

**Correlation id**: il Performer genera un id e lo manda nell'header `X-Correlation-Id`; MuleSoft lo inoltra a .NET, che lo scrive in ogni log e negli errori. Con quell'id si segue una fattura attraverso tutti e tre i sistemi.

## Porte in locale

| Servizio | Porta |
| --- | --- |
| `Invoices.Api` con `dotnet run` | 5080 (http), 7080 (https) |
| `Invoices.Api` in Docker | 8080 (`api:8080` dentro Compose) |
| PostgreSQL | 5433 sull'host (la 5432 è occupata da un altro progetto), `db:5432` dentro Compose |
| Adminer (interfaccia web del DB) | 8082 |
| MuleSoft in locale | 8081 |

Vincoli di rete:

- MuleSoft in esecuzione sul PC raggiunge l'API in Docker su `localhost:8080`; su CloudHub (il cloud di MuleSoft) no, servirebbe un tunnel.
- Il robot UiPath deve girare sul PC (robot unattended collegato a Orchestrator). Le esecuzioni "Serverless" del piano gratuito girano nel cloud di UiPath e non vedono `localhost`.

## Segreti

| Segreto | Dove sta | Mai in |
| --- | --- | --- |
| Password del database | `.env` (Docker), user-secrets (sviluppo) | `appsettings.json`, repository |
| API key MuleSoft → .NET | `.env` / user-secrets lato .NET, secure properties lato MuleSoft | file di configurazione in chiaro |
| URL e credenziali del robot | Asset e Credential di Orchestrator | `Config.xlsx`, workflow |

## Organizzazione delle parti MuleSoft e UiPath

Quando si arriva a quelle fasi:

- `mule/invoice-process-api/`: progetto Maven creato da Anypoint Code Builder. Flusso in `src/main/mule/invoice-process-api.xml`, contratto OAS in `src/main/resources/api/`, trasformazioni DataWeave in `src/main/resources/dw/`, Secure Properties per l'accesso al backend e script locali di build e avvio in `scripts/`. La configurazione della soglia per ambiente e i test MUnit in `src/test/munit/` sono previsti nelle tappe successive.
- `uipath/InvoiceDispatcher/` e `uipath/InvoicePerformer/` (quest'ultimo dal template REFramework). Si committano `project.json`, i workflow, `Data/Config.xlsx`, `.objects/`, `.screenshots/`; non si committa `.local/`.
- `samples/invoices/`: fatture di prova inventate (6 sotto soglia, 2 sopra, 1 senza partita IVA, 1 con totale illeggibile, 1 duplicato con nome diverso). Le cartelle di lavoro `samples/inbox`, `processed`, `failed`, `reports` sono escluse da Git.
