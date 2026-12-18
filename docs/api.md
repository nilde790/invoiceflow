# Contratti API (bozza)

Questo documento accompagna la specifica OpenAPI generata da `Invoices.Api` e il [contratto OAS di `invoice-process-api`](../mule/invoice-process-api/src/main/resources/api/invoice-process-api.openapi.json). Le funzionalità delle fasi successive sono indicate come previste.

## Convenzioni comuni

- JSON in `camelCase`, date in formato ISO 8601 (`2026-11-15`), importi come numeri JSON (`1250` o `1250.00`) salvati in PostgreSQL con scala 2, valuta ISO 4217 (`EUR`).
- Partita IVA sempre normalizzata: prefisso paese + numero, maiuscolo, senza spazi (`IT01234567890`).
- Errori in formato **Problem Details** (RFC 9457, `application/problem+json`), con due estensioni: `code` (stabile, leggibile da una macchina) e `correlationId`.
- `X-Correlation-Id` è facoltativo per chi chiama `Invoices.Api`. L'API lo restituisce nell'omonimo header di risposta e usa l'identificativo del server se il valore ricevuto è assente o non valido. Un valore valido contiene da 1 a 128 caratteri tra lettere ASCII, cifre, punti, trattini, underscore e due punti.
- `X-Api-Key` da Mule verso `Invoices.Api`, obbligatorio per i percorsi `/api/*`. Una chiave mancante o non valida produce `401` con `code = invalid-api-key`. I percorsi `/health` e `/health/ready` sono accessibili senza chiave.
- Liste paginate: `{ "items": [...], "page": 1, "pageSize": 20, "totalCount": 57 }`.

## Stati della fattura

```mermaid
stateDiagram-v2
    [*] --> Received: POST /api/invoices
    Received --> PendingApproval: submit
    Received --> Approved: approve (sotto soglia, decidedBy = system)
    PendingApproval --> Approved: approve
    PendingApproval --> Rejected: reject (motivo obbligatorio)
    Approved --> Paid: pay (extra)
    Rejected --> [*]
    Paid --> [*]
```

Ogni transizione non prevista restituisce `409` con `code = invalid-state-transition`.

Per G8, `POST /api/invoices/{id}/approve` riceve `{"decidedBy":"system"}` per l'approvazione automatica ([DTO](../src/Invoices.Api/Features/Invoices/Dtos/ApproveInvoiceRequest.cs)). `POST /api/invoices/{id}/submit` porta la fattura in `PendingApproval` usando l'ID nel percorso.

## Invoices.Api (.NET, porta 8080 in Docker)

```text
GET  /api/suppliers
POST /api/suppliers                      201 | 400 | 409 duplicate-supplier
GET  /api/suppliers/{vatNumber}

POST /api/invoices                       201 | 400 | 409 duplicate-invoice
GET  /api/invoices?status=&supplierVat=&page=&pageSize=
GET  /api/invoices/{id}                  200 | 404
POST /api/invoices/{id}/submit           200 | 409 invalid-state-transition
POST /api/invoices/{id}/approve          200 | 409 invalid-state-transition
POST /api/invoices/{id}/reject           200 | 400 motivo mancante | 409
POST /api/invoices/{id}/pay              200 | 409                         (extra)

GET  /health                             liveness
GET  /health/ready                       readiness (database raggiungibile)
```

### Esempio: `POST /api/invoices`

```json
{
  "supplierVatNumber": "IT01234567890",
  "number": "2026/118",
  "issueDate": "2026-11-15",
  "currency": "EUR",
  "totalAmount": 1250.00,
  "source": "uipath-robot"
}
```

Risposta `201 Created`, header `Location: /api/invoices/{id}`:

```json
{
  "id": "0b9a1c2e-5f0e-4d4f-9a52-3d1f1f6c7a10",
  "supplierVatNumber": "IT01234567890",
  "number": "2026/118",
  "issueDate": "2026-11-15",
  "currency": "EUR",
  "totalAmount": 1250.00,
  "status": "Received",
  "source": "uipath-robot",
  "receivedAt": "2026-12-03T09:41:00Z"
}
```

### Esempio: errore di duplicato

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Fattura già registrata",
  "status": 409,
  "detail": "Esiste già la fattura 2026/118 del fornitore IT01234567890.",
  "instance": "/api/invoices",
  "code": "duplicate-invoice",
  "existingInvoiceId": "0b9a1c2e-5f0e-4d4f-9a52-3d1f1f6c7a10",
  "correlationId": "a3f1c0de-1111-2222-3333-444455556666"
}
```

`existingInvoiceId` serve a Mule per rispondere in modo idempotente (vedi [architettura.md](architettura.md#gestione-degli-errori)). Il campo è presente quando l'API riesce a ritrovare la fattura già registrata.

## invoice-process-api (Mule, porta 8081)

Il [contratto OpenAPI](../mule/invoice-process-api/src/main/resources/api/invoice-process-api.openapi.json) descrive `POST /api/v1/invoices`. La risposta contiene `id` e `status`, con `201` per una fattura nuova e `200` se era già registrata (gestione del duplicato prevista in G8).

La **verifica G7** ha confermato che il POST è collegato a .NET e crea una fattura reale in stato `Received`. La decisione di processo che porterà la fattura ad `Approved` o `PendingApproval` è la prossima tappa. Le altre operazioni nel seguente elenco sono previste per fasi successive.

```text
POST /api/v1/invoices                  chiamata dal robot: registra e decide il percorso
GET  /api/v1/invoices/pending          fatture in attesa di approvazione
GET  /api/v1/invoices/{id}
POST /api/v1/invoices/{id}/approval    { "decision": "approve" | "reject", "reason": "..." }
POST /api/v1/invoices/xml              (extra) FatturaPA XML in ingresso, senza robot
```

Stesso formato di errore di `Invoices.Api` (Problem Details), così robot e assistente AI gestiscono un solo formato.

### Input dal robot (prima della normalizzazione DataWeave)

```json
{
  "supplierVat": " it01234567890 ",
  "invoiceNumber": "2026/118",
  "invoiceDate": "15/11/2026",
  "total": "1.250,00",
  "currency": null,
  "sourceFile": "fattura_118.pdf",
  "queueItemId": "12345"
}
```

Il [mapping G7](../mule/invoice-process-api/src/main/resources/dw/create-invoice-request.dwl) rinomina i campi per il DTO .NET, converte `dd/MM/uuuu` in ISO 8601 e interpreta l'importo con il locale italiano. L'API .NET normalizza la partita IVA. Il mapping usa `EUR` quando `currency` è assente o `null`, come convenzione degli esempi di laboratorio, e fissa `source` a `uipath-robot`. I metadati `sourceFile` e `queueItemId` appartengono all'ingresso del robot.

La coercizione numerica con il pattern `#,##0.##` accetta anche alcuni raggruppamenti irregolari e più di due decimali. Una validazione rigorosa del formato italiano richiede una regola esplicita di ingresso, da valutare nelle fasi successive.
