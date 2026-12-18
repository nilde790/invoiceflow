# Piano di lavoro

20 giorni, circa 3–4 ore al giorno. Il backend .NET va veloce; il tempo va soprattutto a MuleSoft e UiPath.

**Come si lavora**: il codice ripetitivo (entità, DTO, configurazione, Dockerfile, documenti) si genera in fretta; i pezzi che insegnano qualcosa (macchina a stati, gestione errori, flussi MuleSoft, DataWeave, REFramework) si scrivono con calma e si discutono. Ogni blocco chiude con tre domande sul perché delle scelte.

## Punto di ripresa — G8

**G7 è conclusa.** Nella prova del 18 dicembre 2026 una richiesta PowerShell simulava il robot, Mule eseguiva il mapping e chiamava realmente `POST /api/invoices` su .NET. Abbiamo verificato in PostgreSQL che la fattura fittizia `G7-TEST-20261218-153623` esiste, con lo stesso ID restituito da Mule, stato `Received`, importo `1250.00`, data `2026-11-15`, valuta `EUR` e sorgente `uipath-robot`.

- Il flusso corrente in [invoice-process-api.xml](../mule/invoice-process-api/src/main/mule/invoice-process-api.xml) usa APIkit, `Transform Message`, POST al backend con Secure Properties e mapping della risposta `{ id, status }`. Il mapping della richiesta è in [create-invoice-request.dwl](../mule/invoice-process-api/src/main/resources/dw/create-invoice-request.dwl).
- L'ambiente verificato comprende Mule locale sulla porta `8081`, API .NET in Docker sulla `8080`, PostgreSQL raggiungibile da Windows sulla `5433` e dall'API su `db:5432`. Nell'ambiente di sviluppo usare i container `invoiceflow-db-1` e `invoiceflow-api-1`. Il precedente `invoiceflow-db` è fermo e usa il volume `invoiceflow-pgdata`. Il database Compose usa `invoiceflow_postgres-data`.
- Per avvio e build usare le [procedure locali del README](../README.md#avvio-locale-di-mule). La richiesta di prova può riutilizzare il fornitore fittizio `IT01234567890` già verificato nel database, scegliendo ogni volta un numero di fattura univoco. Docker e l'inserimento delle credenziali locali possono richiedere l'intervento dell'utente.
- Backend, configurazione Docker e flusso Mule locale delle tappe precedenti sono già implementati e utilizzati nella prova G7. Per i criteri complessivi di G1–G6, gli esiti della CI e della pubblicazione su Exchange restano da confermare.

Il **primo passo di G8** è leggere i contratti di `POST /api/invoices/{id}/approve` e `/submit` e decidere con l'utente la soglia configurabile. L'architettura propone 5.000 € come esempio. In seguito introdurre il ramo di scelta, chiamare la transizione .NET appropriata, restituire lo stato effettivo, gestire la notifica sopra soglia e il solo `409 duplicate-invoice` come successo. La soglia è espressa in euro nell'esempio e il trattamento delle altre valute è una decisione aperta.

## Fase 1 — Backend .NET, Docker, CI (giorni 1–4)

**Fatto quando**: `git clone` + `docker compose up` avvia API e database; da Scalar si crea, filtra e approva una fattura; un duplicato dà 409; la CI è verde.

- [ ] **G1 — Dominio, database, endpoint.** Entità e stati, macchina a stati, `DbContext` con indice unico P.IVA + numero e importi `decimal(18,2)`, PostgreSQL 18 in Docker, migration, endpoint con DTO, OpenAPI + Scalar.
- [ ] **G2 — Errori e qualità.** `ProblemDetails` + `IExceptionHandler`, 409 con `existingInvoiceId`, API key, correlation id, log strutturati, health check, user-secrets.
- [ ] **G3 — Test.** Unit test della macchina a stati; test d'integrazione con `WebApplicationFactory` + Testcontainers (creazione, duplicato, transizione non valida).
- [ ] **G4 — Docker e CI.** Dockerfile multi-stage, `.dockerignore`, `compose.yaml` (api + postgres + adminer), `.env.example`, GitHub Actions (build, test, immagine).

## Fase 2 — MuleSoft (giorni 5–10)

**Fatto quando**: una chiamata a `POST /api/v1/invoices` produce una fattura nel database con lo stato giusto in base alla soglia, gli errori del backend arrivano al chiamante in un formato unico e il flusso principale ha un test MUnit.

- [ ] **G5 — Avvio.** Attivazione del trial Anypoint (30 giorni, non prima di oggi), IDE, specifica OAS 3.0 in Design Center, pubblicazione su Exchange, primo flusso.
- [ ] **G6 — APIkit e backend.** Flussi generati dalla specifica, chiamata a .NET con API key da secure properties, configurazione per ambiente.
- [x] **G7 — DataWeave.** Mapping dall'input del robot al modello .NET in un file `.dwl` separato, POST reale al backend e persistenza verificata nel database.
- [ ] **G8 — Logica di processo.** Soglia in configurazione, approvazione automatica oppure attesa + notifica, 409 trattato come successo.
- [ ] **G9 — Errori.** Gestore globale in formato Problem Details, retry solo sugli errori transitori, correlation id fino a .NET.
- [ ] **G10 — Test ed extra.** MUnit con backend simulato; endpoint per la FatturaPA XML.

## Fase 3 — UiPath (giorni 11–15)

**Fatto quando**: 10 PDF nella cartella → 8 fatture registrate, 2 in `failed/` con motivo, report CSV; spegnendo il backend a metà nessuna fattura si perde.

- [ ] **G11 — Ambiente e dati.** Account Community, Studio, Orchestrator, asset; fatture di prova.
- [ ] **G12 — Dispatcher.** Un elemento in coda per file, con hash del file come riferimento univoco.
- [ ] **G13 — Performer (1).** REFramework: inizializzazione e recupero degli elementi dalla coda.
- [ ] **G14 — Performer (2).** Estrazione, errori di business, chiamata a MuleSoft, spostamento dei file.
- [ ] **G15 — Esecuzione reale.** Robot unattended sul PC, prova di resilienza, report CSV.

## Fase 4 — Canale AI e demo (giorni 16–18)

**Fatto quando**: un client MCP elenca le fatture in attesa e ne approva una; README, ADR e video di 3 minuti pronti.

- [ ] **G16 — MCP in MuleSoft.** MCP Connector 1.x con tre strumenti (`list_pending_invoices`, `get_invoice`, `approve_invoice`), Claude Code come client. Piano B: MCP direttamente in .NET con `ModelContextProtocol.AspNetCore`.
- [ ] **G17 — UiPath con coding agent.** Confronto tra il Performer scritto a mano e una modifica fatta da Claude Code con le UiPath skills.
- [ ] **G18 — Demo.** Diagrammi, ADR (API-led, coda + REFramework, MCP passando da MuleSoft), limiti noti, video.

## Fase 5 — Margine (giorni 19–20)

- [ ] **G19** — Recupero, oppure un extra: deploy su CloudHub 2.0 con policy, Document Understanding, OpenTelemetry.
- [ ] **G20** — Ripasso del progetto: saperlo spiegare e difendere ogni scelta.

## Se il tempo non basta

Si taglia in quest'ordine: CloudHub → FatturaPA XML → G17 → MCP (passa al piano B) → MUnit oltre il flusso principale.
