using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Dataverse.EntityFrameworkCore.Configuration;
using Dataverse.EntityFrameworkCore.Save.Serialization;

namespace Dataverse.EntityFrameworkCore.Save.Batch;

internal class BatchContentBuilder
{
    /// <summary>
    /// Builds the multipart/mixed body for an OData $batch request from the change tracker state.
    /// Returns <c>null</c> if there are no changes.
    /// </summary>
    public string? Build(
        Guid batchId,
        string baseAddress,
        ChangeTracker changeTracker,
        Microsoft.EntityFrameworkCore.Metadata.IModel model,
        Func<Guid>? guidCreator = null)
    {
        guidCreator ??= Guid.NewGuid;
        if (!changeTracker.HasChanges()) return null;

        var changeSetId = guidCreator();
        var sb = new StringBuilder();
        var nl = Environment.NewLine;
        sb.Append($"--batch_{batchId}{nl}");
        sb.Append($"Content-Type: multipart/mixed; boundary=changeset_{changeSetId}{nl}");
        sb.Append(nl);

        var entries = changeTracker.Entries().ToArray();
        int contentId = 0;

        // Deletes
        var deleted = entries.Where(e => e.State == EntityState.Deleted).ToArray();
        var deletedM2M = deleted.Where(d => d.Metadata.IsManyToManyJoinEntity()).ToArray();
        foreach (var d in deletedM2M)
        {
            var data = d.Metadata.GetManyToManyEntityData()
                ?? throw new InvalidOperationException("ManyToManyEntityData not found.");
            var leftEntityType = model.GetEntityTypes().First(et => et.ClrType == data.LeftEntityType);
            var leftKeyValue = d.Property(data.LeftForeignKey).CurrentValue;
            var leftEntitySet = leftEntityType.GetEntitySetName();
            var rightKeyValue = d.Property(data.RightForeignKey).CurrentValue;
            var path = $"{leftEntitySet}({leftKeyValue})/{data.NavigationFromLeft}({rightKeyValue})/$ref";
            AppendDelete(sb, changeSetId, ref contentId, path, nl);
        }

        deleted = deleted.Except(deletedM2M).ToArray();
        foreach (var entry in deleted)
        {
            if (entry.Metadata.FindAnnotation(nameof(ODataBindManyToManyData))?.Value is ODataBindManyToManyData oDataBindManyToManyData)
            {
                var principalEntityType = model.GetEntityTypes().First(et => et.ClrType == oDataBindManyToManyData.PrincipalType);
                var principalEntitySet = principalEntityType.GetEntitySetName();
                var navigation = principalEntityType.FindNavigation(oDataBindManyToManyData.PrincipalNavigationPropertyName);
                var fkToParentName = navigation!.ForeignKey.Properties[0].Name;
                var fkToParentValue = entry.Property(fkToParentName).CurrentValue;
                var targetEntityId = entry.Property(oDataBindManyToManyData.RelForeignKeyToTarget.Member.Name);
                var path = $"{principalEntitySet}({fkToParentValue})/{oDataBindManyToManyData.PrincipalNavigationLogicalName}({targetEntityId.CurrentValue})/$ref";
                AppendDelete(sb, changeSetId, ref contentId, path, nl);
            }
            else
            {
                var pkProp = entry.Metadata.FindPrimaryKey()!.Properties[0];
                var pkValue = entry.Property(pkProp).CurrentValue;
                AppendDelete(sb, changeSetId, ref contentId, $"{entry.Metadata.GetEntitySetName()}({pkValue})", nl);
            }
        }

        // Adds
        var added = entries.Where(e => e.State == EntityState.Added).ToArray();
        var addedM2M = added.Where(a => a.Metadata.IsManyToManyJoinEntity()).ToArray();
        added = added.Except(addedM2M).ToArray();
        added = FkDependencySorter.Sort(added);

        foreach (var entry in added)
        {
            if (entry.Metadata.FindAnnotation(nameof(ODataBindManyToManyData))?.Value is ODataBindManyToManyData oDataBindManyToManyData)
            {
                var principalEntityType = model.GetEntityTypes().First(et => et.ClrType == oDataBindManyToManyData.PrincipalType);
                var principalEntitySet = principalEntityType.GetEntitySetName();
                var navigation = principalEntityType.FindNavigation(oDataBindManyToManyData.PrincipalNavigationPropertyName);
                var fkToParentName = navigation!.ForeignKey.Properties[0].Name;
                var fkToParentValue = entry.Property(fkToParentName).CurrentValue;
                var path = $"{principalEntitySet}({fkToParentValue})/{oDataBindManyToManyData.PrincipalNavigationLogicalName}/$ref";
                var targetEntityId = entry.Property(oDataBindManyToManyData.RelForeignKeyToTarget.Member.Name);
                var body = $"{{{nl}    \"@odata.id\": \"{baseAddress}{oDataBindManyToManyData.TargetEntitySet}({targetEntityId.CurrentValue})\"{nl}}}";
                AppendPost(sb, changeSetId, ref contentId, path, body, nl);
            }
            else
            {
                var properties = JsonEntitySerializer.GetPropertiesRecursively(entry)
                    .Where(p => p.CurrentValue != p.Metadata.GetDefaultValue())
                    .Where(p => !p.IsDataverseReadOnly())
                    .ToArray();
                var json = JsonEntitySerializer.CreateJsonWithProperties(properties);
                AppendPost(sb, changeSetId, ref contentId, entry.Metadata.GetEntitySetName(), json, nl);
            }
        }

        foreach (var a in addedM2M)
        {
            var data = a.Metadata.GetManyToManyEntityData()
                ?? throw new InvalidOperationException("ManyToManyEntityData not found.");
            var leftEntityType = model.GetEntityTypes().First(et => et.ClrType == data.LeftEntityType);
            var leftKeyValue = a.Property(data.LeftForeignKey).CurrentValue;
            var leftEntitySet = leftEntityType.GetEntitySetName();
            var rightEntityType = model.GetEntityTypes().First(et => et.ClrType == data.RightEntityType);
            var rightKeyValue = a.Property(data.RightForeignKey).CurrentValue;
            var rightEntitySet = rightEntityType.GetEntitySetName();
            var path = $"{leftEntitySet}({leftKeyValue})/{data.NavigationFromLeft}/$ref";
            var body = $"{{{nl}    \"@odata.id\": \"{baseAddress}{rightEntitySet}({rightKeyValue})\"{nl}}}";
            AppendPost(sb, changeSetId, ref contentId, path, body, nl);
        }

        // Modifies
        var modified = entries.Where(e => e.State == EntityState.Modified).ToArray();
        foreach (var entry in modified)
        {
            var properties = JsonEntitySerializer.GetPropertiesRecursively(entry)
                .Where(p => p.IsModified)
                .Where(p => !p.IsDataverseReadOnly())
                .ToArray();
            var json = JsonEntitySerializer.CreateJsonWithProperties(properties);
            var pkProp = entry.Metadata.FindPrimaryKey()!.Properties[0];
            var pkValue = entry.Property(pkProp).CurrentValue;
            var path = $"{entry.Metadata.GetEntitySetName()}({pkValue})";
            AppendPatch(sb, changeSetId, ref contentId, path, json, nl);
        }

        sb.Append($"--changeset_{changeSetId}--{nl}");
        sb.Append(nl);
        sb.Append($"--batch_{batchId}--{nl}");

        return sb.ToString();
    }

    private static void AppendDelete(StringBuilder sb, Guid changeSetId, ref int contentId, string path, string nl)
    {
        sb.Append($"--changeset_{changeSetId}{nl}");
        sb.Append($"Content-Type: application/http{nl}");
        sb.Append($"Content-Transfer-Encoding: binary{nl}");
        sb.Append($"Content-ID: {contentId++}{nl}");
        sb.Append(nl);
        sb.Append($"DELETE /{Consts.ApiDataPath}{path} HTTP/1.1{nl}");
        sb.Append(nl);
    }

    private static void AppendPost(StringBuilder sb, Guid changeSetId, ref int contentId, string path, string body, string nl)
    {
        sb.Append($"--changeset_{changeSetId}{nl}");
        sb.Append($"Content-Type: application/http{nl}");
        sb.Append($"Content-Transfer-Encoding: binary{nl}");
        sb.Append($"Content-ID: {contentId++}{nl}");
        sb.Append(nl);
        sb.Append($"POST /{Consts.ApiDataPath}{path} HTTP/1.1{nl}");
        sb.Append($"Content-Type: application/json{nl}");
        sb.Append(nl);
        sb.Append(body);
        sb.Append(nl);
        sb.Append(nl);
    }

    private static void AppendPatch(StringBuilder sb, Guid changeSetId, ref int contentId, string path, string body, string nl)
    {
        sb.Append($"--changeset_{changeSetId}{nl}");
        sb.Append($"Content-Type: application/http{nl}");
        sb.Append($"Content-Transfer-Encoding: binary{nl}");
        sb.Append($"Content-ID: {contentId++}{nl}");
        sb.Append(nl);
        sb.Append($"PATCH /{Consts.ApiDataPath}{path} HTTP/1.1{nl}");
        sb.Append($"Content-Type: application/json{nl}");
        sb.Append(nl);
        sb.Append(body);
        sb.Append(nl);
        sb.Append(nl);
    }
}
