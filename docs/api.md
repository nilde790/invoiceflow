# Contratti API (bozza)

Bozza di partenza: la fonte di verità diventa la specifica OpenAPI generata da `Invoices.Api` (fase 1) e la specifica OAS di `invoice-process-api` pubblicata su Exchange (fase 2).

## Convenzioni comuni

- JSON in `camelCase`, date in formato ISO 8601 (`2026-11-15`), importi come numeri decimali con due cifre (`1250.00`), valuta ISO 4217 (`EUR`).
- Partita IVA sempre normalizzata: prefisso paese + numero, maiuscolo, senza spazi (`IT01234567890`).
- Errori in formato **Problem Details** (RFC 9457, `application/problem+json`), con due estensioni: `code` (stabile, leggibile da una macchina) e `correlationId`.
- Header: `X-Correlation-Id` su tutte le chiamate; `X-Api-Key` da Mule verso `Invoices.Api`.
- Liste paginate: `{ "items": [...], "page": 1, "pageSize": 20, "totalCount": 57 }`.

## Stati della fattura

```mermaid
stateDiagram-v2
    [*] --> Received: POST /api/invoices
    Received --> PendingApproval: submit
    Received --> Approved: approve (sotto soglia, approvedBy = system)
    PendingApproval --> Approved: approve
    PendingApproval --> Rejected: reject (motivo obbligatorio)
    Approved --> Paid: pay (extra)
    Rejected --> [*]
    Paid --> [*]
```

Ogni transizione non prevista restituisce `409` con `code = invalid-state-transition`.

## Invoices.Api (.NET, porta 8080 in Docker)

```text
GET  /api/suppliers
POST /api/suppliers                      201 | 400 | 409 P.IVA già presente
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

`existingInvoiceId` serve a Mule per rispondere in modo idempotente (vedi [architettura.md](architettura.md#gestione-degli-errori)).

## invoice-process-api (Mule, porta 8081)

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
