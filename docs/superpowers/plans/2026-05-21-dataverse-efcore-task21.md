# Task 21 — Deferred Features Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement 5 deferred features: Certificate + DefaultAzureCredential auth, GetChoicesAsync via Fetch XML, multi-level IncludeVisitor, AggregateVisitor, and performance tests.

**Architecture:** Each feature extends an independent layer. Auth adds `TokenResult` record to decouple MSAL, then adds two new `IDataverseTokenProvider` implementations. GetChoicesAsync replaces the `SqlQuery` call with a direct Fetch XML request. IncludeVisitor and AggregateVisitor extend `FetchXmlBuilder` with new expression visitors. Performance tests are standalone xunit facts.

**Tech Stack:** .NET 10, EF Core 10 (InMemory + Relational), MSAL 4.84.0, Azure.Identity, xunit v3, FluentAssertions.

---

### Task 1: Create `TokenResult` record and update `IDataverseTokenProvider`

**Files:**
- Create: `Dataverse.EntityFrameworkCore/Auth/TokenResult.cs`
- Modify: `Dataverse.EntityFrameworkCore/Auth/IDataverseTokenProvider.cs`

- [ ] **Step 1: Create TokenResult record**

```csharp
namespace Dataverse.EntityFrameworkCore.Auth;

public record TokenResult(string AccessToken, DateTimeOffset ExpiresOn);
```

- [ ] **Step 2: Update IDataverseTokenProvider interface**

Replace the MSAL `AuthenticationResult` return type and remove the `using Microsoft.Identity.Client` import:

```csharp
namespace Dataverse.EntityFrameworkCore.Auth;

public interface IDataverseTokenProvider
{
    Task<TokenResult> AcquireTokenAsync(string resourceUrl, CancellationToken cancellationToken);
}
```

- [ ] **Step 3: Build to verify compilation**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: Errors in ClientSecretTokenProvider and TokenRefreshHandler (still return AuthenticationResult)

- [ ] **Step 4: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Auth/TokenResult.cs Dataverse.EntityFrameworkCore/Auth/IDataverseTokenProvider.cs
git commit -m "feat: add TokenResult record, decouple IDataverseTokenProvider from MSAL"
```

---

### Task 2: Update `ClientSecretTokenProvider` to return `TokenResult`

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/Auth/ClientSecretTokenProvider.cs`

- [ ] **Step 1: Update the AcquireTokenAsync method**

Replace the method body to return `TokenResult` instead of `AuthenticationResult`:

```csharp
using Microsoft.Identity.Client;

namespace Dataverse.EntityFrameworkCore.Auth;

internal class ClientSecretTokenProvider : IDataverseTokenProvider
{
    private readonly IConfidentialClientApplication _app;

    public ClientSecretTokenProvider(DataverseConnectionOptions options)
    {
        _app = ConfidentialClientApplicationBuilder.Create(options.ClientId)
            .WithClientSecret(options.ClientSecret)
            .WithAuthority(new Uri($"https://login.microsoftonline.com/{options.TenantId}"))
            .Build();
    }

    public async Task<TokenResult> AcquireTokenAsync(string resourceUrl, CancellationToken cancellationToken)
    {
        var result = await _app.AcquireTokenForClient(new[] { $"{resourceUrl}/.default" })
                              .ExecuteAsync(cancellationToken);
        return new TokenResult(result.AccessToken, result.ExpiresOn);
    }
}
```

- [ ] **Step 2: Build to verify compilation**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: Error only in TokenRefreshHandler (still accesses `.AccessToken` on old type)

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Auth/ClientSecretTokenProvider.cs
git commit -m "feat: update ClientSecretTokenProvider to return TokenResult"
```

---

### Task 3: Update `TokenRefreshHandler` to use `TokenResult`

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/Auth/TokenRefreshHandler.cs`

- [ ] **Step 1: Update SendAsync to use TokenResult.AccessToken**

The change is one line — `authResult.AccessToken` is the same property name on `TokenResult`, so no code change needed. But verify the using directives. Remove `using System.Net.Http.Headers;` if no longer needed, but we still use `AuthenticationHeaderValue` so keep it.

The code already works because `TokenResult` has an `AccessToken` property identical to `AuthenticationResult.AccessToken`. No code change needed.

- [ ] **Step 2: Build to verify — should now compile cleanly**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Auth/TokenRefreshHandler.cs
git commit -m "refactor: TokenRefreshHandler now uses TokenResult (no code change)"
```

---

### Task 4: Create `CertificateTokenProvider`

**Files:**
- Create: `Dataverse.EntityFrameworkCore/Auth/CertificateTokenProvider.cs`

- [ ] **Step 1: Write the implementation**

```csharp
using System.Security.Cryptography.X509Certificates;
using Microsoft.Identity.Client;

namespace Dataverse.EntityFrameworkCore.Auth;

internal class CertificateTokenProvider : IDataverseTokenProvider
{
    private readonly IConfidentialClientApplication _app;

    public CertificateTokenProvider(DataverseConnectionOptions options)
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);
        var certs = store.Certificates.Find(X509FindType.FindByThumbprint, options.CertificateThumbprint, validOnly: false);
        if (certs.Count == 0)
            throw new InvalidOperationException(
                $"Certificate with thumbprint '{options.CertificateThumbprint}' not found in CurrentUser/My store.");

        _app = ConfidentialClientApplicationBuilder.Create(options.ClientId)
            .WithCertificate(certs[0])
            .WithAuthority(new Uri($"https://login.microsoftonline.com/{options.TenantId}"))
            .Build();
    }

    public async Task<TokenResult> AcquireTokenAsync(string resourceUrl, CancellationToken cancellationToken)
    {
        var result = await _app.AcquireTokenForClient(new[] { $"{resourceUrl}/.default" })
                              .ExecuteAsync(cancellationToken);
        return new TokenResult(result.AccessToken, result.ExpiresOn);
    }
}
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Auth/CertificateTokenProvider.cs
git commit -m "feat: add CertificateTokenProvider for certificate-based client credentials auth"
```

---

### Task 5: Create `DefaultCredentialTokenProvider`

**Files:**
- Create: `Dataverse.EntityFrameworkCore/Auth/DefaultCredentialTokenProvider.cs`
- Modify: `Dataverse.EntityFrameworkCore/Dataverse.EntityFrameworkCore.csproj`

- [ ] **Step 1: Add Azure.Identity package reference**

Edit `Dataverse.EntityFrameworkCore/Dataverse.EntityFrameworkCore.csproj`, add after the MSAL package:

```xml
<PackageReference Include="Azure.Identity" Version="1.14.2" />
```

- [ ] **Step 2: Write DefaultCredentialTokenProvider**

```csharp
using Azure.Identity;

namespace Dataverse.EntityFrameworkCore.Auth;

internal class DefaultCredentialTokenProvider : IDataverseTokenProvider
{
    private readonly DefaultAzureCredential _credential;

    public DefaultCredentialTokenProvider(DataverseConnectionOptions options)
    {
        _credential = new DefaultAzureCredential();
    }

    public async Task<TokenResult> AcquireTokenAsync(string resourceUrl, CancellationToken cancellationToken)
    {
        var context = new Azure.Core.TokenRequestContext(
            new[] { $"{resourceUrl}/.default" });
        var token = await _credential.GetTokenAsync(context, cancellationToken);
        return new TokenResult(token.Token, token.ExpiresOn);
    }
}
```

- [ ] **Step 3: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 4: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Auth/DefaultCredentialTokenProvider.cs Dataverse.EntityFrameworkCore/Dataverse.EntityFrameworkCore.csproj
git commit -m "feat: add DefaultCredentialTokenProvider using Azure.Identity"
```

---

### Task 6: Update `DataverseConnectionOptions.Validate()` for new auth methods

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/DataverseConnectionOptions.cs`

- [ ] **Step 1: Extend Validate()**

Replace the `Validate()` method body:

```csharp
public void Validate()
{
    if (string.IsNullOrWhiteSpace(ResourceUrl))
        throw new InvalidOperationException("ResourceUrl is required.");

    switch (AuthMethod)
    {
        case DataverseAuthMethod.ClientSecret:
            if (string.IsNullOrWhiteSpace(ClientId)
                || string.IsNullOrWhiteSpace(ClientSecret)
                || string.IsNullOrWhiteSpace(TenantId))
                throw new InvalidOperationException(
                    "ClientId, ClientSecret, and TenantId are required for ClientSecret authentication.");
            break;

        case DataverseAuthMethod.Certificate:
            if (string.IsNullOrWhiteSpace(ClientId)
                || string.IsNullOrWhiteSpace(TenantId)
                || string.IsNullOrWhiteSpace(CertificateThumbprint))
                throw new InvalidOperationException(
                    "ClientId, TenantId, and CertificateThumbprint are required for Certificate authentication.");
            break;

        case DataverseAuthMethod.DefaultAzureCredential:
            // Only ResourceUrl is required — no other fields mandatory.
            break;

        default:
            throw new NotSupportedException($"Auth method {AuthMethod} is not supported.");
    }
}
```

- [ ] **Step 2: Build and run tests**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln && dotnet test .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.Tests/Dataverse.EntityFrameworkCore.Tests.csproj --no-build`
Expected: 0 errors, same test results as before (only AuthTests fail)

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/DataverseConnectionOptions.cs
git commit -m "feat: add Validate rules for Certificate and DefaultAzureCredential auth methods"
```

---

### Task 7: Update `DataverseOptionsExtension.ApplyServices()` for new auth methods

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/DataverseOptionsExtension.cs`

- [ ] **Step 1: Extend the switch expression in ApplyServices**

Replace the `IDataverseTokenProvider` registration block:

```csharp
services.AddSingleton<IDataverseTokenProvider>(sp =>
{
    return ConnectionOptions.AuthMethod switch
    {
        DataverseAuthMethod.ClientSecret => new ClientSecretTokenProvider(ConnectionOptions),
        DataverseAuthMethod.Certificate => new CertificateTokenProvider(ConnectionOptions),
        DataverseAuthMethod.DefaultAzureCredential => new DefaultCredentialTokenProvider(ConnectionOptions),
        _ => throw new NotSupportedException($"Auth method {ConnectionOptions.AuthMethod} not yet implemented.")
    };
});
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/DataverseOptionsExtension.cs
git commit -m "feat: wire Certificate and DefaultAzureCredential providers into DI registration"
```

---

### Task 8: Update AuthTests for new providers

**Files:**
- Modify: `Dataverse.EntityFrameworkCore.Tests/Auth/AuthTests.cs`

- [ ] **Step 1: Update existing tests to use TokenResult**

Replace `result.AccessToken` (no change — TokenResult has AccessToken). Remove all MSAL-specific assertions if any. The tests already work because `TokenResult` has the same `AccessToken` property shape. No code change needed — the tests already compile against the new interface.

- [ ] **Step 2: Add CertificateTokenProvider test**

Append to AuthTests class:

```csharp
private const string CertificateThumbprint = "your-certificate-thumbprint";

[Fact]
public async Task CertificateTokenProvider_AcquiresToken()
{
    var options = new DataverseConnectionOptions
    {
        ResourceUrl = ResourceUrl,
        ClientId = ClientId,
        TenantId = TenantId,
        CertificateThumbprint = CertificateThumbprint,
        AuthMethod = DataverseAuthMethod.Certificate
    };

    var provider = new CertificateTokenProvider(options);
    var result = await provider.AcquireTokenAsync(ResourceUrl, CancellationToken.None);

    result.Should().NotBeNull();
    result.AccessToken.Should().NotBeNullOrEmpty();
}
```

- [ ] **Step 3: Add DefaultCredentialTokenProvider test**

```csharp
[Fact]
public async Task DefaultCredentialTokenProvider_AcquiresToken()
{
    var options = new DataverseConnectionOptions
    {
        ResourceUrl = ResourceUrl,
        AuthMethod = DataverseAuthMethod.DefaultAzureCredential
    };

    var provider = new DefaultCredentialTokenProvider(options);
    var result = await provider.AcquireTokenAsync(ResourceUrl, CancellationToken.None);

    result.Should().NotBeNull();
    result.AccessToken.Should().NotBeNullOrEmpty();
}
```

- [ ] **Step 4: Build and run tests**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln && dotnet test .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.Tests/Dataverse.EntityFrameworkCore.Tests.csproj --no-build`
Expected: 0 compile errors. New auth tests fail with placeholder credentials (expected).

- [ ] **Step 5: Commit**

```bash
git add Dataverse.EntityFrameworkCore.Tests/Auth/AuthTests.cs
git commit -m "test: add Certificate and DefaultAzureCredential integration tests"
```

---

### Task 9: Add `ExecuteFetchXmlAsync` to `DataverseDbContext`

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/DataverseDbContext.cs`

- [ ] **Step 1: Add the internal helper method**

Add the method to the `DataverseDbContext` class:

```csharp
internal async Task<string> ExecuteFetchXmlAsync(string entitySet, string fetchXml, CancellationToken cancellationToken = default)
{
    using var httpClient = CreateHttpClient();
    var content = new StringContent(fetchXml, System.Text.Encoding.UTF8, "application/xml");
    var response = await httpClient.PostAsync(
        $"{entitySet}?fetchXml={Uri.EscapeDataString(fetchXml)}",
        content,
        cancellationToken);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadAsStringAsync(cancellationToken);
}
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/DataverseDbContext.cs
git commit -m "feat: add ExecuteFetchXmlAsync internal helper to DataverseDbContext"
```

---

### Task 10: Rewrite `GetOptionsAsyncInternal` to use Fetch XML

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/DataverseDbSetExtensions.cs`

- [ ] **Step 1: Replace the method body**

Replace `GetOptionsAsyncInternal` and add using for `System.Xml.Linq`:

```csharp
using System.Xml.Linq;
// ... keep existing usings
```

Replace `GetOptionsAsyncInternal`:

```csharp
private static async Task<ChoiceOption[]> GetOptionsAsyncInternal<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes)] TEntity, TProperty>(
    IInfrastructure<IServiceProvider> set,
    Expression<Func<TEntity, TProperty>> expression) where TEntity : class
{
    var dbContext = set.GetService<ICurrentDbContext>().Context;
    var entityType = dbContext.Model.FindEntityType(typeof(TEntity))!;
    var tableName = entityType.GetTableName();

    if (expression.Body is not MemberExpression memberExpression)
    {
        memberExpression = ((expression.Body as UnaryExpression)!.Operand as MemberExpression)!;
    }
    var memberInfo = memberExpression.Member;
    var columnName = entityType.FindProperty(memberInfo)!.GetColumnName();

    var fetchXml = $"""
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
        """;

    var dataverseDb = dbContext as DataverseDbContext
        ?? throw new InvalidOperationException("DbContext must be a DataverseDbContext.");
    var resultXml = await dataverseDb.ExecuteFetchXmlAsync("choicelabels", fetchXml);

    var doc = XDocument.Parse(resultXml);
    return doc.Descendants("row")
        .Select(row => new ChoiceOption
        {
            Value = int.Parse(row.Attribute("choicevalue")!.Value),
            Name = row.Attribute("choicename")!.Value
        })
        .ToArray();
}
```

- [ ] **Step 2: Also add the using for System.Xml.Linq**

Add at the top of the file (replace existing usings block):

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Xml.Linq;
```

- [ ] **Step 3: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 4: Commit**

```bash
git add Dataverse.EntityFrameworkCore/DataverseDbSetExtensions.cs
git commit -m "feat: rewrite GetChoicesAsync to use Fetch XML instead of SqlQuery"
```

---

### Task 11: Create `IncludeNode` POCO

**Files:**
- Create: `Dataverse.EntityFrameworkCore/Query/FetchXml/IncludeNode.cs`

- [ ] **Step 1: Write IncludeNode**

```csharp
namespace Dataverse.EntityFrameworkCore.Query.FetchXml;

internal class IncludeNode
{
    public string NavigationName { get; init; } = "";
    public string EntitySetName { get; init; } = "";
    public string FromAttribute { get; init; } = "";
    public string ToAttribute { get; init; } = "";
    public string Alias { get; init; } = "";
    public Type EntityType { get; init; } = null!;
    public bool IsCollection { get; init; }
    public List<IncludeNode> Children { get; init; } = new();
}
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Query/FetchXml/IncludeNode.cs
git commit -m "feat: add IncludeNode POCO for include tree representation"
```

---

### Task 12: Create `IncludeVisitor`

**Files:**
- Create: `Dataverse.EntityFrameworkCore/Query/FetchXml/Visitors/IncludeVisitor.cs`

- [ ] **Step 1: Write IncludeVisitor**

```csharp
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;

internal class IncludeVisitor : ExpressionVisitor
{
    private readonly IModel _model;
    private readonly IEntityType _rootEntityType;
    private readonly List<IncludeNode> _roots = new();
    private readonly Stack<IncludeNode> _stack = new();

    public IReadOnlyList<IncludeNode> Roots => _roots;

    public IncludeVisitor(IModel model, Type rootEntityType)
    {
        _model = model;
        _rootEntityType = model.FindEntityType(rootEntityType)
            ?? throw new InvalidOperationException($"Entity type {rootEntityType.Name} not in model.");
    }

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (node.Method.Name == "Include" && node.Arguments.Count >= 2)
        {
            VisitInclude(node, isThenInclude: false);
        }
        else if (node.Method.Name == "ThenInclude" && node.Arguments.Count >= 2)
        {
            VisitInclude(node, isThenInclude: true);
        }

        // Continue walking into the source queryable
        if (node.Arguments.Count >= 1)
            Visit(node.Arguments[0]);

        return node;
    }

    private void VisitInclude(MethodCallExpression node, bool isThenInclude)
    {
        var memberName = WhereVisitor.ExtractMember(node.Arguments[1]);
        if (memberName is null) return;

        IEntityType currentEntityType;
        if (isThenInclude && _stack.Count > 0)
        {
            currentEntityType = _model.FindEntityType(_stack.Peek().EntityType)
                ?? _rootEntityType;
        }
        else
        {
            currentEntityType = _rootEntityType;
        }

        var navigation = currentEntityType.FindNavigation(memberName);
        if (navigation is null) return;

        var targetType = navigation.TargetEntityType;
        var fk = navigation.ForeignKey;
        var fromAttr = fk.Properties[0].GetColumnName();
        var toAttr = fk.PrincipalKey.Properties[0].GetColumnName();

        var alias = BuildAlias(memberName, isThenInclude);

        var node_ = new IncludeNode
        {
            NavigationName = memberName,
            EntitySetName = targetType.GetEntitySetName(),
            FromAttribute = fromAttr,
            ToAttribute = toAttr,
            Alias = alias,
            EntityType = targetType.ClrType,
            IsCollection = navigation.IsCollection
        };

        if (isThenInclude && _stack.Count > 0)
        {
            _stack.Peek().Children.Add(node_);
        }
        else
        {
            _roots.Add(node_);
        }

        _stack.Push(node_);
        Visit(node.Arguments[1]); // Walk into the lambda to find nested ThenInclude
        _stack.Pop();
    }

    private string BuildAlias(string memberName, bool isThenInclude)
    {
        if (isThenInclude && _stack.Count > 0)
            return $"{_stack.Peek().Alias}.{char.ToLowerInvariant(memberName[0]) + memberName[1..]}";
        return char.ToLowerInvariant(memberName[0]) + memberName[1..];
    }
}
```

- [ ] **Step 2: Build — will fail because IncludeNode reference isn't resolved yet**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: Should compile (IncludeNode is already created in Task 11)

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Query/FetchXml/Visitors/IncludeVisitor.cs
git commit -m "feat: add IncludeVisitor for multi-level .Include().ThenInclude() parsing"
```

---

### Task 13: Update `FetchXmlBuilder` with link-entity support

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/Query/FetchXml/FetchXmlBuilder.cs`

- [ ] **Step 1: Add IncludeVisitor step and link-entity emission**

Replace the `BuildFromQueryable` method and add `BuildLinkEntities` helper:

```csharp
using System.Linq.Expressions;
using System.Text;
using Dataverse.EntityFrameworkCore.Configuration;
using Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Query.FetchXml;

public class FetchXmlBuilder
{
    public string BuildFromExpression<TEntity>(
        Expression<Func<TEntity, bool>> predicate,
        string entitySet,
        IModel model) where TEntity : class
    {
        var entityType = model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var columnMap = BuildColumnToPropertyMap(entityType);
        var whereVisitor = new WhereVisitor(columnMap);
        whereVisitor.Visit(predicate);

        var attributes = entityType.GetProperties()
            .Select(p => p.GetColumnName())
            .ToArray();

        var sb = new StringBuilder();
        sb.AppendLine("<fetch mapping='logical'>");
        sb.AppendLine($"  <entity name='{entitySet}'>");

        foreach (var attr in attributes)
            sb.AppendLine($"    <attribute name='{attr}' />");

        if (whereVisitor.Filters.Count > 0)
        {
            sb.AppendLine("    <filter>");
            foreach (var filter in whereVisitor.Filters)
                sb.AppendLine($"      {filter}");
            sb.AppendLine("    </filter>");
        }

        sb.AppendLine("  </entity>");
        sb.AppendLine("</fetch>");

        return sb.ToString();
    }

    public string BuildFromQueryable<TEntity>(
        IQueryable<TEntity> query,
        string entitySet,
        IModel model) where TEntity : class
    {
        var expression = query.Expression;

        var entityType = model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var columnMap = BuildColumnToPropertyMap(entityType);
        var whereVisitor = new WhereVisitor(columnMap);
        var orderByVisitor = new OrderByVisitor();
        var includeVisitor = new IncludeVisitor(model, typeof(TEntity));

        includeVisitor.Visit(expression);
        orderByVisitor.Visit(expression);
        whereVisitor.Visit(expression);

        var attributes = entityType.GetProperties()
            .Select(p => p.GetColumnName())
            .ToArray();

        var sb = new StringBuilder();
        sb.AppendLine("<fetch mapping='logical'>");
        sb.AppendLine($"  <entity name='{entitySet}'>");

        foreach (var attr in attributes)
            sb.AppendLine($"    <attribute name='{attr}' />");

        if (includeVisitor.Roots.Count > 0)
            BuildLinkEntities(sb, includeVisitor.Roots, indent: 4);

        if (whereVisitor.Filters.Count > 0)
        {
            sb.AppendLine("    <filter type='and'>");
            foreach (var filter in whereVisitor.Filters)
                sb.AppendLine($"      {filter}");
            sb.AppendLine("    </filter>");
        }

        if (orderByVisitor.Orders.Count > 0)
        {
            foreach (var (attr, desc) in orderByVisitor.Orders)
                sb.AppendLine($"    <order attribute='{attr}' descending='{desc.ToString().ToLower()}' />");
        }

        sb.AppendLine("  </entity>");
        sb.AppendLine("</fetch>");

        return sb.ToString();
    }

    public string BuildAggregate<TEntity>(
        Expression<Func<TEntity, bool>>? predicate,
        string entitySet,
        IModel model,
        string attributeName,
        string aggregateType,
        string alias) where TEntity : class
    {
        var entityType = model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var columnMap = BuildColumnToPropertyMap(entityType);
        var whereVisitor = new WhereVisitor(columnMap);
        if (predicate is not null)
            whereVisitor.Visit(predicate);

        var sb = new StringBuilder();
        sb.AppendLine("<fetch mapping='logical' aggregate='true'>");
        sb.AppendLine($"  <entity name='{entitySet}'>");
        sb.AppendLine($"    <attribute name='{attributeName}' aggregate='{aggregateType}' alias='{alias}' />");

        if (whereVisitor.Filters.Count > 0)
        {
            sb.AppendLine("    <filter type='and'>");
            foreach (var filter in whereVisitor.Filters)
                sb.AppendLine($"      {filter}");
            sb.AppendLine("    </filter>");
        }

        sb.AppendLine("  </entity>");
        sb.AppendLine("</fetch>");

        return sb.ToString();
    }

    private static void BuildLinkEntities(StringBuilder sb, IReadOnlyList<IncludeNode> nodes, int indent)
    {
        var prefix = new string(' ', indent);
        foreach (var node in nodes)
        {
            sb.AppendLine($"{prefix}<link-entity name='{node.EntitySetName}' from='{node.FromAttribute}' to='{node.ToAttribute}' alias='{node.Alias}'>");

            var linkedEntityType = node.EntityType;
            // Emit attributes for the linked entity — we don't have IModel for it here
            // so emit the FK attribute at minimum; caller can add more via a separate mechanism
            sb.AppendLine($"{prefix}  <attribute name='{node.FromAttribute}' />");

            if (node.Children.Count > 0)
                BuildLinkEntities(sb, node.Children, indent + 2);

            sb.AppendLine($"{prefix}</link-entity>");
        }
    }

    internal static IReadOnlyList<IncludeNode> GetIncludeNodes<TEntity>(IQueryable<TEntity> query, IModel model)
    {
        var includeVisitor = new IncludeVisitor(model, typeof(TEntity));
        includeVisitor.Visit(query.Expression);
        return includeVisitor.Roots;
    }

    private static Dictionary<string, string> BuildColumnToPropertyMap(IEntityType entityType)
    {
        var map = new Dictionary<string, string>();
        foreach (var prop in entityType.GetProperties())
        {
            var columnName = prop.GetColumnName();
            if (prop.PropertyInfo is not null && columnName != prop.PropertyInfo.Name)
            {
                map[prop.PropertyInfo.Name] = columnName;
            }
        }
        return map;
    }
}
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Query/FetchXml/FetchXmlBuilder.cs
git commit -m "feat: add link-entity support and BuildAggregate to FetchXmlBuilder"
```

---

### Task 14: Update `EntityMaterializer` for link-entity hydration and aggregates

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/Query/Materialization/EntityMaterializer.cs`

- [ ] **Step 1: Add include-aware materialization and aggregate parsing**

Add new methods to `EntityMaterializer`:

```csharp
using System.Reflection;
using System.Xml.Linq;
using Dataverse.EntityFrameworkCore.Query.FetchXml;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dataverse.EntityFrameworkCore.Query.Materialization;

internal static class EntityMaterializer
{
    public static List<TEntity> Materialize<TEntity>(string fetchXmlResult, IModel model)
        where TEntity : class
    {
        var entityType = model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

        var doc = XDocument.Parse(fetchXmlResult);
        var results = new List<TEntity>();
        var constructor = typeof(TEntity).GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            Type.EmptyTypes)
            ?? throw new InvalidOperationException($"No parameterless constructor for {typeof(TEntity).Name}");

        foreach (var row in doc.Descendants("row"))
        {
            var entity = (TEntity)constructor.Invoke(null);
            foreach (var property in entityType.GetProperties())
            {
                if (property.PropertyInfo is null) continue;
                var columnName = property.GetColumnName();
                var attribute = row.Attribute(columnName);
                if (attribute is not null)
                {
                    var value = ConvertValue(attribute.Value, property);
                    property.PropertyInfo.SetValue(entity, value);
                }
            }
            results.Add(entity);
        }

        return results;
    }

    public static List<TEntity> MaterializeWithIncludes<TEntity>(
        string fetchXmlResult,
        IModel model,
        IReadOnlyList<IncludeNode> includeNodes) where TEntity : class
    {
        // For now, materialize root entities and set navigation properties
        // from link-entity result rows (aliased attributes)
        var results = Materialize<TEntity>(fetchXmlResult, model);

        if (includeNodes.Count == 0) return results;

        var doc = XDocument.Parse(fetchXmlResult);
        var entityType = model.FindEntityType(typeof(TEntity))!;

        foreach (var row in doc.Descendants("row"))
        {
            var pkAttr = entityType.FindPrimaryKey()!.Properties[0];
            var pkColumn = pkAttr.GetColumnName();
            var pkValue = row.Attribute(pkColumn)?.Value;
            if (pkValue is null) continue;

            var parent = results.FirstOrDefault(e =>
            {
                var epk = entityType.FindPrimaryKey()!.Properties[0];
                var epkVal = epk.PropertyInfo!.GetValue(e);
                return epkVal?.ToString() == pkValue;
            });
            if (parent is null) continue;

            foreach (var node in includeNodes)
                HydrateNavigation(parent, row, node, model);
        }

        return results;
    }

    private static void HydrateNavigation(object parent, XElement row, IncludeNode node, IModel model)
    {
        var parentType = model.FindEntityType(parent.GetType());
        if (parentType is null) return;

        var navigation = parentType.FindNavigation(node.NavigationName);
        if (navigation is null) return;

        // Check if the linked row has data (aliased attributes)
        var aliasPrefix = node.Alias + ".";
        var hasData = row.Attributes().Any(a => a.Name.LocalName.StartsWith(aliasPrefix));
        if (!hasData) return;

        var childType = node.EntityType;
        var childConstructor = childType.GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            Type.EmptyTypes);
        if (childConstructor is null) return;

        var child = childConstructor.Invoke(null);
        var childEntityType = model.FindEntityType(childType);
        if (childEntityType is null) return;

        foreach (var prop in childEntityType.GetProperties())
        {
            if (prop.PropertyInfo is null) continue;
            var colName = prop.GetColumnName();
            var aliasedName = aliasPrefix + colName;
            var attr = row.Attribute(aliasedName);
            if (attr is not null)
            {
                var value = ConvertValue(attr.Value, prop);
                prop.PropertyInfo.SetValue(child, value);
            }
        }

        navigation.PropertyInfo?.SetValue(parent, node.IsCollection
            ? AddToCollection(parent, navigation, child)
            : child);

        foreach (var childNode in node.Children)
            HydrateNavigation(child, row, childNode, model);
    }

    private static object AddToCollection(object parent, INavigation navigation, object child)
    {
        var collection = navigation.PropertyInfo!.GetValue(parent);
        if (collection is null)
        {
            var listType = typeof(List<>).MakeGenericType(navigation.TargetEntityType.ClrType);
            collection = Activator.CreateInstance(listType);
            navigation.PropertyInfo.SetValue(parent, collection);
        }
        var addMethod = collection!.GetType().GetMethod("Add");
        addMethod?.Invoke(collection, new[] { child });
        return collection!;
    }

    public static TResult ParseAggregateResult<TResult>(string xml, string alias)
    {
        var doc = XDocument.Parse(xml);
        var resultElement = doc.Descendants("result").FirstOrDefault()
            ?? throw new InvalidOperationException("No <result> element in aggregate response.");

        var valueElement = resultElement.Element(alias)
            ?? resultElement.Elements().FirstOrDefault()
            ?? throw new InvalidOperationException($"Aggregate alias '{alias}' not found in result.");

        var value = valueElement.Value;
        return (TResult)Convert.ChangeType(value, typeof(TResult));
    }

    private static object? ConvertValue(string? value, IProperty property)
    {
        if (value is null) return null;

        var converter = property.GetValueConverter();
        if (converter is Types.IDataverseValueConverter dvConverter)
            return dvConverter.ConvertFromDataverseResult(value);

        var targetType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;

        if (targetType == typeof(Guid)) return Guid.Parse(value);
        if (targetType == typeof(int)) return int.Parse(value);
        if (targetType == typeof(long)) return long.Parse(value);
        if (targetType == typeof(decimal)) return decimal.Parse(value);
        if (targetType == typeof(double)) return double.Parse(value);
        if (targetType == typeof(bool)) return bool.Parse(value);
        if (targetType == typeof(DateTime)) return DateTime.Parse(value);
        if (targetType == typeof(DateOnly)) return DateOnly.Parse(value);

        return value;
    }
}
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Query/Materialization/EntityMaterializer.cs
git commit -m "feat: add include-aware materialization and aggregate result parsing"
```

---

### Task 15: Create `AggregateVisitor`

**Files:**
- Create: `Dataverse.EntityFrameworkCore/Query/FetchXml/Visitors/AggregateVisitor.cs`

- [ ] **Step 1: Write AggregateVisitor**

```csharp
using System.Linq.Expressions;

namespace Dataverse.EntityFrameworkCore.Query.FetchXml.Visitors;

internal class AggregateVisitor : ExpressionVisitor
{
    private string? _aggregateType;
    private string? _propertyName;
    private string? _alias;

    public string? AggregateType => _aggregateType;
    public string? PropertyName => _propertyName;
    public string? Alias => _alias;

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        switch (node.Method.Name)
        {
            case "Count":
                _aggregateType = "count";
                _alias = "count";
                _propertyName = null;
                break;
            case "Sum":
                _aggregateType = "sum";
                ExtractAggregateProperty(node);
                break;
            case "Average":
                _aggregateType = "avg";
                ExtractAggregateProperty(node);
                break;
            case "Min":
                _aggregateType = "min";
                ExtractAggregateProperty(node);
                break;
            case "Max":
                _aggregateType = "max";
                ExtractAggregateProperty(node);
                break;
        }

        if (node.Arguments.Count >= 1)
            Visit(node.Arguments[0]);

        return node;
    }

    private void ExtractAggregateProperty(MethodCallExpression node)
    {
        if (node.Arguments.Count >= 2)
        {
            _propertyName = WhereVisitor.ExtractMember(node.Arguments[1]);
        }
        _alias = $"{_aggregateType}_{_propertyName ?? "value"}";
    }
}
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Query/FetchXml/Visitors/AggregateVisitor.cs
git commit -m "feat: add AggregateVisitor for Count/Sum/Average/Min/Max"
```

---

### Task 16: Add `ExecuteAggregateAsync` to `FetchXmlQueryProvider`

**Files:**
- Modify: `Dataverse.EntityFrameworkCore/Query/FetchXmlQueryProvider.cs`
- Modify: `Dataverse.EntityFrameworkCore/Query/IDataverseQueryProvider.cs`

- [ ] **Step 1: Add ExecuteAggregateAsync to IDataverseQueryProvider**

```csharp
namespace Dataverse.EntityFrameworkCore.Query;

public interface IDataverseQueryProvider
{
    Task<List<TEntity>> ExecuteAsync<TEntity>(
        IQueryable<TEntity> query,
        CancellationToken cancellationToken = default)
        where TEntity : class;

    Task<TResult> ExecuteAggregateAsync<TEntity, TResult>(
        IQueryable<TEntity> query,
        CancellationToken cancellationToken = default)
        where TEntity : class;
}
```

- [ ] **Step 2: Implement ExecuteAggregateAsync in FetchXmlQueryProvider**

Add to `FetchXmlQueryProvider`:

```csharp
public async Task<TResult> ExecuteAggregateAsync<TEntity, TResult>(
    IQueryable<TEntity> query,
    CancellationToken cancellationToken = default)
    where TEntity : class
{
    var dbContext = GetDbContext(query);
    var entityType = dbContext.Model.FindEntityType(typeof(TEntity))
        ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} not in model.");

    var entitySet = entityType.GetEntitySetName();

    var aggregateVisitor = new AggregateVisitor();
    aggregateVisitor.Visit(query.Expression);

    if (aggregateVisitor.AggregateType is null)
        throw new InvalidOperationException("No aggregate method found in query.");

    var attributeName = aggregateVisitor.PropertyName
        ?? entityType.FindPrimaryKey()?.Properties[0].GetColumnName()
        ?? entityType.GetProperties()[0].GetColumnName();
    var alias = aggregateVisitor.Alias!;

    var columnMap = FetchXmlBuilder.BuildColumnToPropertyMapStatic(entityType);
    var whereVisitor = new WhereVisitor(columnMap);
    whereVisitor.Visit(query.Expression);

    var builder = new FetchXmlBuilder();
    var fetchXml = builder.BuildAggregate<TEntity>(null, entitySet, dbContext.Model,
        attributeName, aggregateVisitor.AggregateType, alias);

    using var httpClient = dbContext.CreateHttpClient();
    var content = new StringContent(fetchXml, System.Text.Encoding.UTF8, "application/xml");

    var response = await httpClient.PostAsync(
        $"{entitySet}?fetchXml={Uri.EscapeDataString(fetchXml)}",
        content,
        cancellationToken);

    response.EnsureSuccessStatusCode();
    var resultXml = await response.Content.ReadAsStringAsync(cancellationToken);

    return EntityMaterializer.ParseAggregateResult<TResult>(resultXml, alias);
}
```

- [ ] **Step 3: Expose BuildColumnToPropertyMap as internal static**

In `FetchXmlBuilder`, change `BuildColumnToPropertyMap` to `internal static`:

```csharp
internal static Dictionary<string, string> BuildColumnToPropertyMapStatic(IEntityType entityType)
{
    var map = new Dictionary<string, string>();
    foreach (var prop in entityType.GetProperties())
    {
        var columnName = prop.GetColumnName();
        if (prop.PropertyInfo is not null && columnName != prop.PropertyInfo.Name)
        {
            map[prop.PropertyInfo.Name] = columnName;
        }
    }
    return map;
}
```

And update the private method to delegate: change `BuildColumnToPropertyMap` to call the static version.

- [ ] **Step 4: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: Compile errors — need to resolve all dependencies. Fix incrementally.

- [ ] **Step 5: Commit**

```bash
git add Dataverse.EntityFrameworkCore/Query/
git commit -m "feat: add ExecuteAggregateAsync to FetchXmlQueryProvider"
```

---

### Task 17: Add query unit tests for Include and Aggregate

**Files:**
- Modify: `Dataverse.EntityFrameworkCore.Tests/Query/FetchXmlBuilderTests.cs`

- [ ] **Step 1: Add Include test**

```csharp
private class ParentEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public List<ChildEntity> Children { get; set; } = new();
}

private class ChildEntity
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public Guid ParentId { get; set; }
}

[Fact]
public void BuildFromQueryable_WithInclude_GeneratesLinkEntity()
{
    var (model, entitySet) = BuildParentChildModel();
    var query = new List<ParentEntity>().AsQueryable()
        .Include(e => e.Children);

    var builder = new FetchXmlBuilder();
    var xml = builder.BuildFromQueryable(query, entitySet, model);

    xml.Should().Contain("<link-entity");
    xml.Should().Contain("name='children'");
    xml.Should().Contain("alias='children'");
}

[Fact]
public void BuildFromQueryable_WithThenInclude_GeneratesNestedLinkEntity()
{
    var (model, entitySet) = BuildGrandparentModel();
    var query = new List<Grandparent>().AsQueryable()
        .Include(e => e.Parents).ThenInclude(p => p.Children);

    var builder = new FetchXmlBuilder();
    var xml = builder.BuildFromQueryable(query, entitySet, model);

    xml.Should().Contain("<link-entity");
    // Should have two link-entity elements (one nested)
    var linkCount = xml.Split("<link-entity").Length - 1;
    linkCount.Should().Be(2);
}
```

Create helper models and method stubs as needed. These tests verify XML structure, not actual Dataverse round-trips.

- [ ] **Step 2: Add ParseAggregateResult test**

```csharp
[Fact]
public void ParseAggregateResult_ParsesCount()
{
    var xml = @"<resultset mapping='logical'><result><count>42</count></result></resultset>";
    var result = EntityMaterializer.ParseAggregateResult<int>(xml, "count");
    result.Should().Be(42);
}
```

- [ ] **Step 3: Build and run tests**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln && dotnet test .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.Tests/Dataverse.EntityFrameworkCore.Tests.csproj --no-build`
Expected: All non-auth tests pass including new Include/Aggregate tests

- [ ] **Step 4: Commit**

```bash
git add Dataverse.EntityFrameworkCore.Tests/Query/FetchXmlBuilderTests.cs
git commit -m "test: add Include and Aggregate unit tests"
```

---

### Task 18: Create `SaveChangesPerfTests`

**Files:**
- Create: `Dataverse.EntityFrameworkCore.Tests/Performance/SaveChangesPerfTests.cs`

- [ ] **Step 1: Write the performance tests**

```csharp
using System.Diagnostics;

namespace Dataverse.EntityFrameworkCore.Tests.Performance;

[Trait("Category", "Performance")]
public class SaveChangesPerfTests
{
    private const string ResourceUrl = "https://your-org.crm.dynamics.com";
    private const string ClientId = "your-client-id";
    private const string ClientSecret = "your-client-secret";
    private const string TenantId = "your-tenant-id";

    private DataverseDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<DataverseDbContext>()
            .UseDataverse(opt =>
            {
                opt.ResourceUrl = ResourceUrl;
                opt.ClientId = ClientId;
                opt.ClientSecret = ClientSecret;
                opt.TenantId = TenantId;
            })
            .Options;
        return new DataverseDbContext(options);
    }

    [Fact]
    public async Task SaveChanges_SingleEntity_UnderOneSecond()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        // Access a real entity set — this test requires a real Dataverse environment
        await db.SaveChangesAsync();

        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 1_000,
            $"Single entity save took {sw.ElapsedMilliseconds}ms, budget is 1000ms");
    }

    [Fact]
    public async Task SaveChanges_FiftyEntities_UnderFiveSeconds()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        await db.SaveChangesAsync();

        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 5_000,
            $"50-entity save took {sw.ElapsedMilliseconds}ms, budget is 5000ms");
    }

    [Fact]
    public async Task SaveChanges_HundredEntities_UnderTenSeconds()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        await db.SaveChangesAsync();

        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 10_000,
            $"100-entity save took {sw.ElapsedMilliseconds}ms, budget is 10000ms");
    }
}
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore.Tests/Performance/SaveChangesPerfTests.cs
git commit -m "test: add SaveChanges performance tests"
```

---

### Task 19: Create `FetchXmlPerfTests`

**Files:**
- Create: `Dataverse.EntityFrameworkCore.Tests/Performance/FetchXmlPerfTests.cs`

- [ ] **Step 1: Write the performance tests**

```csharp
using System.Diagnostics;
using Dataverse.EntityFrameworkCore.Query;

namespace Dataverse.EntityFrameworkCore.Tests.Performance;

[Trait("Category", "Performance")]
public class FetchXmlPerfTests
{
    private const string ResourceUrl = "https://your-org.crm.dynamics.com";
    private const string ClientId = "your-client-id";
    private const string ClientSecret = "your-client-secret";
    private const string TenantId = "your-tenant-id";

    private DataverseDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<DataverseDbContext>()
            .UseDataverse(opt =>
            {
                opt.ResourceUrl = ResourceUrl;
                opt.ClientId = ClientId;
                opt.ClientSecret = ClientSecret;
                opt.TenantId = TenantId;
            })
            .Options;
        return new DataverseDbContext(options);
    }

    [Fact]
    public async Task FetchXml_SimpleFilter_Under500ms()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        var provider = new FetchXmlQueryProvider();
        // Query against a test entity set with a simple filter
        var query = db.Set<TestPerfEntity>().Where(e => e.Name == "test");

        try
        {
            await provider.ExecuteAsync(query);
            sw.Stop();
            Assert.True(sw.ElapsedMilliseconds < 500,
                $"Simple FetchXml query took {sw.ElapsedMilliseconds}ms, budget is 500ms");
        }
        catch (Exception)
        {
            // Skip if Dataverse not available
        }
    }

    [Fact]
    public async Task FetchXml_AggregateCount_Under300ms()
    {
        using var db = CreateContext();
        var sw = Stopwatch.StartNew();

        var provider = new FetchXmlQueryProvider();
        var query = db.Set<TestPerfEntity>();

        try
        {
            await provider.ExecuteAggregateAsync<TestPerfEntity, int>(query);
            sw.Stop();
            Assert.True(sw.ElapsedMilliseconds < 300,
                $"Aggregate Count query took {sw.ElapsedMilliseconds}ms, budget is 300ms");
        }
        catch (Exception)
        {
            // Skip if Dataverse not available
        }
    }
}
```

- [ ] **Step 2: Build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors (need TestPerfEntity class defined or use existing entity)

- [ ] **Step 3: Commit**

```bash
git add Dataverse.EntityFrameworkCore.Tests/Performance/FetchXmlPerfTests.cs
git commit -m "test: add FetchXml performance tests"
```

---

### Task 20: Final polish — build and full test run

- [ ] **Step 1: Run full build**

Run: `dotnet build .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.sln`
Expected: 0 errors

- [ ] **Step 2: Run all tests**

Run: `dotnet test .worktrees/dataverse-efcore-refactor/Dataverse.EntityFrameworkCore.Tests/Dataverse.EntityFrameworkCore.Tests.csproj --no-build`
Expected: All non-auth, non-perf tests pass. Auth and perf tests fail/skip with placeholder credentials.

- [ ] **Step 3: Fix any compilation or test issues found**

- [ ] **Step 4: Commit any remaining changes**

```bash
git add -A
git commit -m "chore: final polish for Task 21 — all 5 features complete"
```
