using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Sispro.Data.Repositories;

internal static class RepositoryHelpers
{
    public const int SqlInChunkSize = 400;

    public static int[] NormalizePositiveIds(IReadOnlyCollection<int> ids) =>
        ids.Where(static id => id > 0).Distinct().ToArray();

    public static string AddInParameters(SqliteCommand cmd, string prefix, IReadOnlyList<int> ids)
    {
        List<string> names = new(ids.Count);
        for (int i = 0; i < ids.Count; i++)
        {
            string name = $"${prefix}{i}";
            names.Add(name);
            cmd.Parameters.AddWithValue(name, ids[i]);
        }

        return string.Join(", ", names);
    }

    public static IEnumerable<int[]> ChunkIds(int[] ids, int chunkSize = SqlInChunkSize)
    {
        for (int offset = 0; offset < ids.Length; offset += chunkSize)
        {
            int len = Math.Min(chunkSize, ids.Length - offset);
            int[] slice = new int[len];
            Array.Copy(ids, offset, slice, 0, len);
            yield return slice;
        }
    }

    public static DateTime ParseIsoDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return DateTime.Today;
        }

        string trimmed = raw.Trim();
        if (DateTime.TryParseExact(trimmed, ["yyyy-MM-dd", "yyyy-MM-dd HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime exact))
        {
            return exact.Date;
        }

        if (DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed) ||
            DateTime.TryParse(trimmed, CultureInfo.GetCultureInfo("es-CL"), DateTimeStyles.None, out parsed))
        {
            return parsed.Date;
        }

        return DateTime.Today;
    }
}
