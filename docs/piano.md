# Piano di lavoro

20 giorni, circa 3–4 ore al giorno. Il backend .NET va veloce; il tempo va soprattutto a MuleSoft e UiPath.

**Come si lavora**: il codice ripetitivo (entità, DTO, configurazione, Dockerfile, documenti) si genera in fretta; i pezzi che insegnano qualcosa (macchina a stati, gestione errori, flussi MuleSoft, DataWeave, REFramework) si scrivono con calma e si discutono. Ogni blocco chiude con tre domande sul perché delle scelte.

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
- [ ] **G7 — DataWeave.** Mapping dall'input del robot al modello .NET, in file `.dwl` separati.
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
