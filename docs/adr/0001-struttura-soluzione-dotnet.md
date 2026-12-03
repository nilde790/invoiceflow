# 0001. Struttura della soluzione .NET: Domain separato, infrastruttura nell'Api

- **Stato**: Accettata
- **Data**: 2026-12-03

## Contesto

Le codebase aziendali .NET usano spesso quattro progetti (Api / Application / Domain / Infrastructure, cioè Clean o Onion Architecture). Il progetto ha però pochi giorni a disposizione e un solo sviluppatore. Serve una struttura che insegni la regola importante, "il dominio non dipende da nulla", senza moltiplicare file e cerimonie.

## Decisione

Due progetti di produzione e due di test:

- `Invoices.Domain`: entità, enum degli stati, macchina a stati, eccezioni di dominio. Nessun pacchetto NuGet e nessun riferimento ad altri progetti.
- `Invoices.Api`: endpoint, DTO, `DbContext` di EF Core, configurazione, middleware. Riferisce `Invoices.Domain`.
- `Invoices.Domain.Tests`: unit test, veloci, senza Docker.
- `Invoices.Api.Tests`: test d'integrazione con `WebApplicationFactory` e PostgreSQL in container.

Le versioni dei pacchetti sono centralizzate in `Directory.Packages.props`; le proprietà comuni in `Directory.Build.props`.

## Alternative considerate

- **Un solo progetto**: più semplice, ma niente impedisce al dominio di dipendere da EF Core; la regola resta una convenzione.
- **Quattro progetti (Clean Architecture completa)**: più vicino a molte codebase aziendali, ma per un servizio di queste dimensioni il layer Application sarebbe quasi vuoto.

## Conseguenze

- Il compilatore impedisce al dominio di usare EF Core o ASP.NET Core: la dipendenza sbagliata non compila.
- La macchina a stati si testa senza database, in millisecondi.
- Se il servizio cresce, `Infrastructure` (EF Core, client HTTP) si estrae dall'Api in un progetto separato senza toccare il dominio.
