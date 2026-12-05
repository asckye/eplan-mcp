using System.Globalization;
using Eplan.EplApi.DataModel;
using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Eplan.Adapters;

/// <summary>
/// Reads every non-empty property of an object for the detailed <c>*_get</c> results (M2 design 4.1). Main thread,
/// inside the dispatcher's LockingStep. Every DataModel property list (project, page, function) derives from
/// <see cref="UniversalPropertyList"/>.
/// </summary>
internal static class EplanProperties
{
    /// <summary>
    /// <c>ExistingIds</c> and <c>ExistingValues</c> list every property that exists on the object, empty ones included
    /// (EPLAN XML docs; S6: 1000 in 4 ms); S6 found values that are not <c>IsEmpty</c> but display as "", which
    /// <see cref="EplanText.Read"/> drops. An indexed property throws <c>IndexedPropertyException</c> when read without
    /// an index, even for <c>IsEmpty</c> (S6), so its used indexes are read one by one. Properties EPLAN marks internal
    /// are left out, as the XML docs ask. Every id, value and definition is disposed: without that, reading a project's
    /// properties twice made EPLAN run out of memory and exit (api-notes A36).
    /// The values read the object through native handles of their own and reference neither <paramref name="owner"/> nor
    /// its cached property list, so the owner is kept alive until they are disposed. Collected during the read, the two
    /// released the object's handles on the finalizer thread: computed values went missing, and EPLAN crashed in such a
    /// read (api-notes A80).
    /// </summary>
    public static List<PropertyEntry> Read(StorableObject owner, TextLanguage language)
    {
        UniversalPropertyList properties = owner.Properties;
        AnyPropertyId[] ids = [];
        PropertyValue[] values = [];
        var entries = new List<PropertyEntry>();
        try
        {
            ids = properties.ExistingIds;
            values = properties.ExistingValues;
            for (int i = 0; i < Math.Min(ids.Length, values.Length); i++)
            {
                try
                {
                    Add(entries, ids[i], values[i], language);
                }
                catch (Exception ex) when (ex is IndexedPropertyException or NotIndexedPropertyException or EmptyPropertyException or PropertyNotFoundException)
                {
                    EplanMcp.Bridge.Core.Operations.WriteExceptionDiagnostics.Report(ex);
                    // One property EPLAN cannot read as listed costs that property, not the whole result; which ones do
                    // is not verified on real projects yet (M2 Large tests).
                }
            }
        }
        finally
        {
            // Both arrays whole, so a value without an id (or the reverse) is disposed as well.
            foreach (AnyPropertyId id in ids)
            {
                id.Dispose();
            }

            foreach (PropertyValue value in values)
            {
                value.Dispose();
            }

            GC.KeepAlive(owner);
        }

        return entries;
    }

    private static void Add(List<PropertyEntry> entries, AnyPropertyId id, PropertyValue value, TextLanguage language)
    {
        using PropertyDefinition definition = value.Definition;
        if (definition.IsInternal)
        {
            return;
        }

        // AsString is the number of a built-in property and the identifying name of a user-defined one (EPLAN docs).
        string key = id.AsString;
        int? number = int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;
        string name = string.IsNullOrEmpty(definition.Name) ? key : definition.Name;
        // The display name hides the identifying name a write needs (eplan_project_update name), so both are kept.
        string? identifying = number is null ? key : null;
        if (!definition.IsIndexed)
        {
            if (EplanText.ReadWithLanguage(value, language) is ({ } text, var textLanguage))
            {
                entries.Add(new PropertyEntry { Id = number, Name = name, IdentifyingName = identifying, Value = text, Language = textLanguage });
            }

            return;
        }

        foreach (int index in value.Indexes)
        {
            using PropertyValue item = value[index];
            if (EplanText.ReadWithLanguage(item, language) is ({ } text, var textLanguage))
            {
                entries.Add(new PropertyEntry { Id = number, Index = index, Name = name, IdentifyingName = identifying, Value = text, Language = textLanguage });
            }
        }
    }
}
