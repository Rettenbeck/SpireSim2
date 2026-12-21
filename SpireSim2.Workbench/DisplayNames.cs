using System.Text.RegularExpressions;
using SpireSim2.Core;

namespace SpireSim2.Workbench;

/// <summary>Presentation only; never change definition identifiers or JSON names.</summary>
public static class DisplayNames
{
    public static string Humanize(string text) =>
        Regex.Replace(text, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");

    public static string Card(CardId id) => Humanize(id.ToString());
}
