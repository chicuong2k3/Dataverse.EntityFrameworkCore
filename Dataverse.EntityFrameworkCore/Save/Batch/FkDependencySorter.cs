using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Runtime.CompilerServices;

namespace Dataverse.EntityFrameworkCore.Save.Batch;

internal static class FkDependencySorter
{
    /// <summary>
    /// Topologically sorts Added entries so principals are placed before dependents,
    /// preserving the input snapshot order as a tie-breaker for deterministic output.
    /// </summary>
    public static EntityEntry[] Sort(EntityEntry[] addedEntries)
    {
        if (addedEntries.Length == 0) return addedEntries;

        var orderIndex = new Dictionary<EntityEntry, int>(ReferenceEqualityComparer<EntityEntry>.Instance);
        for (int i = 0; i < addedEntries.Length; i++)
            orderIndex[addedEntries[i]] = i;

        var principalByPk = BuildPrincipalIndex(addedEntries);
        var (outgoing, indegree) = BuildDependencyGraph(addedEntries, principalByPk);

        return TopologicalSort(addedEntries, outgoing, indegree, orderIndex);
    }

    private static Dictionary<EntityKey, EntityEntry> BuildPrincipalIndex(EntityEntry[] entries)
    {
        var index = new Dictionary<EntityKey, EntityEntry>(EntityKey.Comparer);
        foreach (var e in entries)
        {
            var pk = e.Metadata.FindPrimaryKey();
            if (pk is null) continue;
            var pkValues = GetCurrentValues(e, pk.Properties);
            if (pkValues is null) continue;
            index[new EntityKey(e.Metadata, pkValues)] = e;
        }
        return index;
    }

    private static (Dictionary<EntityEntry, HashSet<EntityEntry>> outgoing, Dictionary<EntityEntry, int> indegree)
        BuildDependencyGraph(EntityEntry[] entries, Dictionary<EntityKey, EntityEntry> principalByPk)
    {
        var outgoing = new Dictionary<EntityEntry, HashSet<EntityEntry>>(ReferenceEqualityComparer<EntityEntry>.Instance);
        var indegree = new Dictionary<EntityEntry, int>(ReferenceEqualityComparer<EntityEntry>.Instance);

        foreach (var e in entries)
        {
            outgoing[e] = new HashSet<EntityEntry>(ReferenceEqualityComparer<EntityEntry>.Instance);
            indegree[e] = 0;
        }

        foreach (var dependent in entries)
        {
            foreach (var fk in dependent.Metadata.GetForeignKeys())
            {
                var fkValues = GetCurrentValues(dependent, fk.Properties);
                if (fkValues is null) continue;
                var principalType = fk.PrincipalEntityType;
                if (principalByPk.TryGetValue(new EntityKey(principalType, fkValues), out var principal))
                {
                    if (outgoing[principal].Add(dependent))
                        indegree[dependent]++;
                }
            }
        }

        return (outgoing, indegree);
    }

    private static EntityEntry[] TopologicalSort(
        EntityEntry[] entries,
        Dictionary<EntityEntry, HashSet<EntityEntry>> outgoing,
        Dictionary<EntityEntry, int> indegree,
        Dictionary<EntityEntry, int> orderIndex)
    {
        var ready = indegree.Where(kv => kv.Value == 0).Select(kv => kv.Key).ToList();
        SortBySnapshotOrder(ready, orderIndex);

        var result = new List<EntityEntry>(entries.Length);

        while (ready.Count > 0)
        {
            var n = ready[0];
            ready.RemoveAt(0);
            result.Add(n);

            var dependents = outgoing[n].ToList();
            SortBySnapshotOrder(dependents, orderIndex);
            foreach (var m in dependents)
            {
                indegree[m]--;
                if (indegree[m] == 0)
                {
                    ready.Add(m);
                    SortBySnapshotOrder(ready, orderIndex);
                }
            }
        }

        if (result.Count == entries.Length)
            return result.ToArray();

        var remaining = entries.Except(result).ToList();
        SortBySnapshotOrder(remaining, orderIndex);
        result.AddRange(remaining);
        return result.ToArray();
    }

    private static object?[]? GetCurrentValues(EntityEntry entry, IReadOnlyList<IProperty> properties)
    {
        var values = new object?[properties.Count];
        for (int i = 0; i < properties.Count; i++)
        {
            var v = entry.Property(properties[i].Name).CurrentValue;
            if (v is null) return null;
            values[i] = v;
        }
        return values;
    }

    private static void SortBySnapshotOrder(List<EntityEntry> list, Dictionary<EntityEntry, int> orderIndex)
    {
        list.Sort((a, b) => orderIndex[a].CompareTo(orderIndex[b]));
    }

    private readonly record struct EntityKey(IEntityType EntityType, object?[] KeyValues)
    {
        public static IEqualityComparer<EntityKey> Comparer { get; } = new KeyComparer();

        private sealed class KeyComparer : IEqualityComparer<EntityKey>
        {
            public bool Equals(EntityKey x, EntityKey y)
            {
                if (!ReferenceEquals(x.EntityType, y.EntityType)) return false;
                if (x.KeyValues.Length != y.KeyValues.Length) return false;
                for (int i = 0; i < x.KeyValues.Length; i++)
                    if (!Equals(x.KeyValues[i], y.KeyValues[i])) return false;
                return true;
            }

            public int GetHashCode(EntityKey obj)
            {
                var h = obj.EntityType.GetHashCode();
                foreach (var v in obj.KeyValues)
                    h = (h * 397) ^ (v?.GetHashCode() ?? 0);
                return h;
            }
        }
    }
}

file static class ReferenceEqualityComparer<T> where T : class
{
    public static IEqualityComparer<T> Instance { get; } = new Impl();

    private sealed class Impl : IEqualityComparer<T>
    {
        public bool Equals(T? x, T? y) => ReferenceEquals(x, y);
        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }
}
