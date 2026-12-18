# 0002. Convenzioni del codice: cartelle per feature e analisi statica in build

- **Stato**: Accettata
- **Data**: 2026-12-04

## Contesto

Con le prime entità e i primi endpoint il codice ha iniziato ad avere incoerenze piccole ma reali: `if` senza graffe nonostante la regola in `.editorconfig`, più tipi in un solo file, lunghezze dei campi scritte due volte (nel dominio e nella mappatura EF Core), un progetto di test vuoto che faceva fallire `dotnet test`. Le regole scritte solo in un documento non bastano: servono controlli automatici.

## Decisione

- **Cartelle per feature nell'Api**. `Features/Invoices/` e `Features/Suppliers/` contengono gli endpoint e una sottocartella `Dtos/` per richieste e risposte. `Data/` contiene `DbContext`, le configurazioni delle entità e le migration. `Common/` contiene i tipi condivisi come `PagedResponse<T>`.
- **Errori HTTP**. `Errors/` raccoglie i gestori registrati in `Program.cs` che traducono le eccezioni in risposte HTTP.
- **Un tipo per file**, con il nome del file uguale al nome del tipo; il namespace segue la cartella (regola IDE0130).
- **Una sola fonte di verità per i limiti dei campi**: costanti nel dominio (`Invoice.NumberMaxLength`, `Supplier.NameMaxLength`, `VatNumber.MaxLength`), usate sia dalla validazione sia dalla mappatura EF Core.
- **Analisi statica in build**: `AnalysisLevel=latest-recommended` ed `EnforceCodeStyleInBuild=true` in `Directory.Build.props`; le regole di `.editorconfig` con severità `warning` falliscono la build in CI (`TreatWarningsAsErrors` quando `CI=true`).
- **DTO come contratto**: `RespectNullableAnnotations` e `RespectRequiredConstructorParameters` attivi, quindi un campo `string` mancante o `null` è un 400 e solo i parametri con un valore di default sono facoltativi.
- **Un progetto di test nasce insieme al suo primo test**: un progetto vuoto fa uscire `dotnet test` con codice 8.

## Alternative considerate

- **Cartelle per tipo tecnico** (`Endpoints/`, `Dtos/`, `Validators/`): comune nei progetti più vecchi, ma per modificare una funzionalità bisogna toccare tre cartelle.
- **StyleCop.Analyzers**: più regole, ma è un pacchetto in più e molte regole si sovrappongono a quelle dell'SDK.

## Conseguenze

- Aggiungere una funzionalità vuol dire aggiungere una cartella in `Features/`, senza toccare le altre.
- Un'incoerenza di stile la segnala il compilatore, non la code review.
- Cambiare la lunghezza di un campo richiede di modificare una costante e generare una migration: il dominio e il database non possono divergere.
