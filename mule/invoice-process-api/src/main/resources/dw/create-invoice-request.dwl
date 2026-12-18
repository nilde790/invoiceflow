%dw 2.0
input payload application/json
output application/json
---
{
    supplierVatNumber: payload.supplierVat,
    number: payload.invoiceNumber,
    issueDate: payload.invoiceDate
        as Date {format: "dd/MM/uuuu", mode: "STRICT"}
        as String {format: "uuuu-MM-dd"},
    currency: payload.currency default "EUR",
    totalAmount: payload.total as Number {format: "#,##0.##", locale: "it"},
    source: "uipath-robot"
}
