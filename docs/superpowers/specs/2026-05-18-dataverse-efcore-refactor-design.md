# Dataverse.EntityFrameworkCore — Architecture Refactor Design

## Summary

Refactor the existing `Dataverse.EntityFrameworkCore` library from a SqlServer-provider-based architecture to a clean **Pluggable Adapter** pattern. Read operations use **Fetch XML** (better for complex queries, aggregates, reporting). Write operations use **OData `$batch`** (only protocol that supports mutations). The library presents a standard EF Core `DbContext` surface to consumers.

## Motivation

1. **LINQ queries** — Current `.FromOData()` is experimental. Need full LINQ expression → query translation.
2. **Performance** — Fetch XML runs server-side with Dataverse query optimizer; OData client-side filtering is wasteful for complex reads.
3. **Clean architecture** — Remove the SqlServer dependency (Dataverse is not SQL). Make the codebase honest about what it does.
4. **Auth robustness** — Fix missing token cache (every HTTP call currently creates a new `ConfidentialClientApplication`).

## Architecture

```
Consumer: DbContext (standard EF Core API)
              |
DataverseDbContext  ── owns ──> IHttpClientFactory, ILogger
     |                    |
     |  IQueryProvider    |  IWriteProvider
     |  (READ)            |  (WRITE)
     v                    v
FetchXmlQueryProvider   ODataWriteProvider
     |                    |
FetchXmlBuilder         BatchContentBuilder
(expr tree visitor)     (multipart/mixed $batch)
```

### Layers (top to bottom)

1. **DataverseDbContext** — Entry point. Extends `DbContext`. Uses InMemory provider for model building/validation. Replaces `IQueryCompiler` service at the EF Core level to intercept all LINQ queries and route them to `IQueryProvider`. Overrides `SaveChangesAsync` to delegate to `IWriteProvider`.
2. **Auth** — `IDataverseTokenProvider` with MSAL in-memory token cache. Per-request `DelegatingHandler` chain: token attach → retry/rate-limit → inner HTTP handler.
3. **Configuration** — Fluent API extensions on `EntityTypeBuilder` / `PropertyBuilder`. Conventions auto-infer column names, OData bind names, read-only fields. Explicit config only for deviations.
4. **Query** — `FetchXmlQueryProvider` translates LINQ expression trees to Fetch XML via `FetchXmlBuilder` (ExpressionVisitor). HTTP POST to `/api/data/v9.2/<entityset>?fetchXml=...`. Materializes results into tracked entities.
5. **Save** — `ODataWriteProvider` reads `ChangeTracker` entries, sorts by FK dependency (topological), builds OData `$batch` multipart/mixed request. Handles `@odata.bind` for relationships, N:N intersect entities.
6. **Types** — `IDataverseValueConverter` (two-way: .NET ↔ Dataverse Web API). Built-in converters: `OptionSetValue`, `EntityReference`, `Money`, `DateOnly`, `Boolean`.
7. **Transport** — `IHttpClientFactory` named clients. `RetryDelegatingHandler` (429 → `Retry-After`, 5xx → exponential backoff). Correlation ID header per request.

### What changes from current code

| Aspect | Current | New |
|--------|---------|-----|
| DB provider | SqlServer (used only for model validation) | InMemory provider for model building only; all query/update operations are intercepted and routed to Dataverse HTTP APIs |
| Read protocol | OData only (experimental `.FromOData()`) | Fetch XML (primary), OData optional |
| Write protocol | OData $batch (keep) | OData $batch (keep, refactored into `ODataWriteProvider`) |
| Token cache | None (new `CCA` per request) | MSAL singleton with in-memory cache |
| Auth methods | Client secret only | Client secret, certificate, DefaultAzureCredential |
| LINQ support | None | Full expression tree → Fetch XML translator |

## Project Structure

```
Dataverse.EntityFrameworkCore/
  DataverseDbContext.cs
  DataverseConnectionOptions.cs
  UseDataverseExtensions.cs

  Auth/
    IDataverseTokenProvider.cs
    ClientSecretTokenProvider.cs
    CertificateTokenProvider.cs
    DefaultCredentialTokenProvider.cs
    TokenRefreshHandler.cs

  Configuration/
    EntityTypeBuilderExtensions.cs      (ToEntitySet)
    PropertyBuilderExtensions.cs        (IsReadOnly, HasDataverseLookup)
    RelationshipBuilderExtensions.cs    (UsingDataverseRelationship)
    Conventions/
      DataverseConventionSet.cs
      ColumnNamingConvention.cs
      LookupConvention.cs
      PrimaryKeyConvention.cs
      ReadOnlyFieldsConvention.cs

  Query/
    IDataverseQueryProvider.cs
    FetchXmlQueryProvider.cs
    FetchXml/
      FetchXmlBuilder.cs
      Visitors/
        WhereVisitor.cs
        SelectVisitor.cs
        OrderByVisitor.cs
        IncludeVisitor.cs
        AggregateVisitor.cs
    Materialization/
      EntityMaterializer.cs

  Save/
    IDataverseWriteProvider.cs
    ODataWriteProvider.cs
    Batch/
      BatchContentBuilder.cs
      ChangeSetBuilder.cs
      FkDependencySorter.cs
    Serialization/
      JsonEntitySerializer.cs
      ODataBindResolver.cs

  Types/
    OptionSetValue.cs
    EntityReference.cs
    Money.cs
    IDataverseValueConverter.cs
    Converters/
      OptionSetConverter.cs
      EntityReferenceConverter.cs
      MoneyConverter.cs
      DateOnlyConverter.cs
      BooleanConverter.cs

  Transport/
    DataverseHttpClientFactory.cs
    RetryPolicy.cs
    RateLimitHandler.cs
    CorrelationIdHandler.cs
```

### Organization rules

1. **Folder = namespace** — `Auth/` is `Dataverse.EntityFrameworkCore.Auth`.
2. **Top-down dependency** — `Query/` and `Save/` depend on `Transport/` and `Types/`. They do NOT depend on each other. Only `DataverseDbContext` wires them together.
3. **Interface at folder root, impl in subfolder** — e.g. `Query/IDataverseQueryProvider.cs` at root, `Query/FetchXml/` contains the implementation.

## Model Configuration API

### Conventions (applied automatically)

| Convention | Rule |
|------------|------|
| ColumnNaming | PascalCase .NET → lowercase Dataverse (`Name` → `name`) |
| LookupColumn | FK property → column `_<navprop>value` |
| ODataBind | FK property → bind name = navigation property name, lowercase |
| PrimaryKey | Property named `Id` or `{Entity}Id` → GUID PK, column = lowercase |
| EntitySet | `ToTable("account")` → entity set = pluralize → `accounts` |
| ReadOnlyFields | `createdon`, `modifiedon`, `createdby`, `modifiedby`, `owningbusinessunit`, `ownerid` → auto `IsReadOnly` |

### Explicit configuration (only when conventions don't fit)

```csharp
// Entity set differs from pluralized table name
entity.ToEntitySet("custom_entityset_name");

// FK: entity IS in the model — conventions handle everything
entity.HasOne(a => a.Owner).WithMany().HasForeignKey(a => a.OwnerId);
// No extra config. Infers: column="_ownerid_value", bind="ownerid"

// FK: entity NOT in the model — one method
entity.HasDataverseLookup(a => a.BusinessUnitId, entitySet: "businessunits");
// Infers: column="_businessunitid_value", bind="businessunitid"

// Read-only override
entity.Property(a => a.CustomField).IsReadOnly();

// Many-to-many
entity.HasMany(a => a.Contacts)
      .WithMany(c => c.Accounts)
      .UsingDataverseRelationship("account_contacts");
```

## Connection & Auth

```csharp
services.AddDbContext<MyContext>(options => options.UseDataverse(dataverse =>
{
    dataverse.ResourceUrl("https://org.crm.dynamics.com");

    // Auth — pick one:
    dataverse.AuthenticateWith.ClientSecret(clientId, clientSecret, tenantId);
    // OR dataverse.AuthenticateWith.Certificate(clientId, cert, tenantId);
    // OR dataverse.AuthenticateWith.DefaultAzureCredential();

    // Optional
    dataverse.ApiVersion("v9.2");
    dataverse.RetryPolicy(new DataverseRetryOptions { MaxRetries = 3 });
    dataverse.Timeout(TimeSpan.FromSeconds(30));
}));
```

### HTTP pipeline (per request)

```
TokenRefreshHandler → RetryHandler → InnerHandler (HttpClient)
   |- Attach Bearer    |- 429: Retry-After
   |- Retry on 401     |- 5xx: exponential backoff
```

## Implementation Order

1. **Auth & Transport** — `DataverseConnectionOptions`, `IDataverseTokenProvider`, `ClientSecretTokenProvider`, `TokenRefreshHandler`, `RetryHandler`, `UseDataverse()` DI registration. Integration test: call real Dataverse API.
2. **Types** — `IDataverseValueConverter`, `OptionSetValue`, `EntityReference`, `Money`, built-in converters.
3. **Configuration** — Port existing extension methods, add conventions, redesign API (`HasDataverseLookup`, `IsReadOnly`, `UsingDataverseRelationship`).
4. **Save (OData Write)** — Extract `SaveChangesAsync` logic into `ODataWriteProvider`, `BatchContentBuilder`, `FkDependencySorter`.
5. **Query (Fetch XML)** — `FetchXmlBuilder` expression visitor, `FetchXmlQueryProvider`, entity materialization.
6. **Polish** — Additional auth methods (certificate, DefaultAzureCredential), `GetOptionsAsync`, performance tests.

## Testing Strategy

- **Unit tests**: Each `ExpressionVisitor` in isolation, `BatchContentBuilder` with known inputs, `FkDependencySorter` with graph scenarios, converter round-trips.
- **Integration tests**: Against a real Dataverse sandbox. Create/read/update/delete entities. FK ordering. Many-to-many. Read-only fields. Token cache verify (only 1 token call for N requests). Retry on simulated failures.
- **Offline tests** (keep existing patterns): Pre-recorded HTTP responses for deterministic test runs.
