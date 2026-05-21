# Dataverse EF Core — Task 21 Design Spec

**Date:** 2026-05-21
**Branch:** `refactor/dataverse-efcore`
**Scope:** 5 deferred features from the original refactor plan

---

## Overview

Task 21 comprises 5 independent features deferred from the initial 21-task refactor plan. Each extends a different layer of the library: Auth, Query (Fetch XML), Extensions, and Performance testing.

---

## Item 1: Certificate + DefaultAzureCredential Auth

### Files to create
- `Auth/CertificateTokenProvider.cs` — MSAL-based cert auth
- `Auth/DefaultCredentialTokenProvider.cs` — wraps `Azure.Identity.DefaultAzureCredential`

### Files to modify
- `DataverseConnectionOptions.cs` — add Validate() rules for Certificate and DefaultAzureCredential
- `DataverseOptionsExtension.cs` — add switch cases in `ApplyServices`
- `Dataverse.EntityFrameworkCore.csproj` — add `Azure.Identity` package reference
- `Auth/IDataverseTokenProvider.cs` — change return type from `AuthenticationResult` to custom `TokenResult` record (decouples from MSAL)

### Design

**TokenResult record** (replaces `AuthenticationResult` in the interface):

```csharp
public record TokenResult(string AccessToken, DateTimeOffset ExpiresOn);
```

All three providers (`ClientSecretTokenProvider`, `CertificateTokenProvider`, `DefaultCredentialTokenProvider`) implement `IDataverseTokenProvider` and return `TokenResult`. This removes MSAL coupling from the abstraction layer.

**CertificateTokenProvider:**
- Uses `ConfidentialClientApplicationBuilder` with `.WithCertificate()`
- Finds certificate by thumbprint via `CertificateStore.Find(X509FindType.FindByThumbprint, thumbprint)`
- Same `AcquireTokenForClient` pattern as ClientSecret

**DefaultCredentialTokenProvider:**
- Wraps `new DefaultAzureCredential()` from `Azure.Identity`
- Calls `DefaultAzureCredential.GetTokenAsync(new TokenRequestContext(scopes))`
- Maps `Azure.Identity.AccessToken` → `TokenResult`

**TokenRefreshHandler** updated to use `TokenResult.AccessToken` instead of `authResult.AccessToken`.

**DataverseConnectionOptions.Validate()** extended:
- `Certificate` auth requires `ClientId`, `TenantId`, `CertificateThumbprint`
- `DefaultAzureCredential` auth requires only `ResourceUrl` (no other fields mandatory)

---

## Item 2: Multi-level IncludeVisitor

### Files to create
- `Query/FetchXml/Visitors/IncludeVisitor.cs`
- `Query/FetchXml/IncludeNode.cs`

### Files to modify
- `Query/FetchXml/FetchXmlBuilder.cs` — add include step, emit `<link-entity>` blocks
- `Query/Materialization/EntityMaterializer.cs` — hydrate navigation properties from link-entity results

### Design

**IncludeNode** — a tree structure representing the include chain:

```csharp
internal class IncludeNode
{
    public string NavigationName { get; init; }      // e.g., "Contacts"
    public string EntitySetName { get; init; }        // e.g., "contacts"
    public string FromAttribute { get; init; }        // FK on linked entity
    public string ToAttribute { get; init; }          // PK on parent entity
    public string Alias { get; init; }                // unique alias for column prefixing
    public Type EntityType { get; init; }             // CLR type of navigation target
    public List<IncludeNode> Children { get; init; } = new();
}
```

**IncludeVisitor:**
- Inherits `ExpressionVisitor`
- Walks `.Include()`, `.ThenInclude()`, `.Include().ThenInclude()` chains
- Uses `IModel` to resolve navigation property target types and FK metadata
- Builds a tree of `IncludeNode`
- Generates unique aliases per level (root = no alias, level 1 = nav name, level 2 = nav.nested, etc.)

**FetchXmlBuilder augmentation:**
- New method `AddLinkEntities(StringBuilder, IReadOnlyList<IncludeNode>)` called from `BuildFromQueryable`
- Recursively emits `<link-entity>` elements with proper `name`, `from`, `to`, `alias` attributes
- Each `<link-entity>` includes `<attribute>` elements for all properties of the linked entity type
- Deeply nested `.ThenInclude()` chains produce nested `<link-entity>` nodes

**EntityMaterializer augmentation:**
- After materializing root entities, walk the include tree
- For each `<link-entity>` result row, find the matching parent entity, create/hydrate the child entity, and set the navigation property
- Column aliasing: linked entity attributes are prefixed `{alias}.{column}` in the Fetch XML result (Dataverse convention for `<link-entity>`)
- Supports `ICollection<T>` (one-to-many), `T` reference (many-to-one), and nested then-includes

### Example

```csharp
db.Accounts.Include(a => a.Contacts).ThenInclude(c => c.Address).ToList();
```

Generates:

```xml
<fetch mapping='logical'>
  <entity name='accounts'>
    <attribute name='accountid' />
    <attribute name='name' />
    <link-entity name='contacts' from='accountid' to='accountid' alias='contacts'>
      <attribute name='contactid' />
      <attribute name='fullname' />
      <link-entity name='addresses' from='contactid' to='contactid' alias='contacts.address'>
        <attribute name='addressid' />
        <attribute name='city' />
      </link-entity>
    </link-entity>
  </entity>
</fetch>
```

---

## Item 3: AggregateVisitor

### Files to create
- `Query/FetchXml/Visitors/AggregateVisitor.cs`

### Files to modify
- `Query/FetchXml/FetchXmlBuilder.cs` — add `BuildAggregate()` method
- `Query/FetchXmlQueryProvider.cs` — add `ExecuteAggregateAsync<TResult>()`
- `Query/Materialization/EntityMaterializer.cs` — add aggregate result parsing

### Design

**AggregateVisitor:**
- Inherits `ExpressionVisitor`
- Detects aggregate method calls: `Count`, `Sum`, `Average`, `Min`, `Max`
- Extracts the aggregated property name (for Sum/Average/Min/Max) or uses primary key (for Count)
- Stores a list of `(PropertyName, AggregateType, Alias)` tuples

**LINQ to Fetch XML mapping:**

| LINQ | Fetch XML |
|------|-----------|
| `.Count()` | `<attribute name='{pk}' aggregate='count' alias='count' />` |
| `.Count(x => condition)` | Above + `<filter>` from WhereVisitor |
| `.Sum(x => x.P)` | `<attribute name='{P}' aggregate='sum' alias='sum_P' />` |
| `.Average(x => x.P)` | `<attribute name='{P}' aggregate='avg' alias='avg_P' />` |
| `.Min(x => x.P)` | `<attribute name='{P}' aggregate='min' alias='min_P' />` |
| `.Max(x => x.P)` | `<attribute name='{P}' aggregate='max' alias='max_P' />` |

**FetchXmlBuilder.BuildAggregate():**
- Sets `<fetch mapping='logical' aggregate='true'>`
- Only includes the aggregated attribute(s), not all entity attributes
- Accepts optional filter from WhereVisitor
- Uses WhereVisitor for predicate extraction (e.g., `Count(x => x.Status == 1)`)

**FetchXmlQueryProvider.ExecuteAggregateAsync<TResult>():**
- Builds aggregate Fetch XML, sends the request
- Parses the aggregate result XML
- Aggregate results come back as:
  ```xml
  <resultset mapping='logical'>
    <result>
      <count>42</count>
    </result>
  </resultset>
  ```
- Returns the scalar value cast to `TResult`

**EntityMaterializer** — add `ParseAggregateResult<TResult>(string xml)` that extracts the aggregate value from `<result>` elements.

---

## Item 4: GetChoicesAsync via Fetch XML

### Files to modify
- `DataverseDbSetExtensions.cs` — rewrite `GetOptionsAsyncInternal`
- `DataverseDbContext.cs` — add internal `ExecuteFetchXmlAsync(string entitySet, string fetchXml)` helper

### Design

Replace the `SqlQuery<ChoiceOption>()` call with a Fetch XML approach:

1. Build a Fetch XML query against the `choicelabels` system entity:
   ```xml
   <fetch mapping='logical'>
     <entity name='choicelabels'>
       <attribute name='choicevalue' />
       <attribute name='choicename' />
       <filter type='and'>
         <condition attribute='tablename' operator='eq' value='{tableName}' />
         <condition attribute='columnname' operator='eq' value='{columnName}' />
       </filter>
     </entity>
   </fetch>
   ```

2. Call `DataverseDbContext.ExecuteFetchXmlAsync("choicelabels", fetchXml)` to get the XML result

3. Parse the `<row>` elements, mapping `choicevalue` → `ChoiceOption.Value` (int) and `choicename` → `ChoiceOption.Name` (string)

**DataverseDbContext.ExecuteFetchXmlAsync:** A thin internal helper that:
- Creates an `HttpClient` via the existing factory
- POSTs the fetch XML string to `{entitySet}?fetchXml={Uri.EscapeDataString(fetchXml)}`
- Returns the raw XML response string

The public API surface (`GetIntOptionsAsync<TEntity>`, `GetEnumOptionsAsync<TEntity, TEnum>`) stays unchanged — only the internal implementation changes.

---

## Item 5: Performance/Load Tests

### Files to create
- `Dataverse.EntityFrameworkCore.Tests/Performance/SaveChangesPerfTests.cs`
- `Dataverse.EntityFrameworkCore.Tests/Performance/FetchXmlPerfTests.cs`

### Design

**Approach:** xunit facts with `Stopwatch`-based timing, tagged `[Trait("Category", "Performance")]`. Skipped when no credentials configured.

**Credentials:** Read from the same test configuration as existing integration tests (environment variables or config file).

**Thresholds (soft — warn on failure):**

| Operation | Budget |
|-----------|--------|
| 1 entity save (single batch) | < 1s |
| 50 entity save (single batch) | < 5s |
| 100 entity save (single batch) | < 10s |
| Simple FetchXml query (eq filter, no includes) | < 500ms |
| FetchXml query with 2-level include | < 1s |
| FetchXml aggregate (Count) | < 300ms |
| Token acquisition (cached) | < 10ms |

**What they test:**
- `SaveChangesPerfTests`: Create test entities, save in batches of varying sizes, measure round-trip time. Verify batches complete within budget.
- `FetchXmlPerfTests`: Run queries against a real Dataverse environment with varying complexity (simple filter, multi-condition, with includes, aggregates). Measure end-to-end latency.

**Test data:** Use a dedicated test entity (e.g., `creec_thing` from existing tests) with pre-seeded data to ensure consistent query results.
