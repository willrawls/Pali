using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Pali.Core;

public sealed class CanonIndex(string databasePath)
{
    public string DatabasePath => databasePath;
    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString());
        connection.Open(); return connection;
    }
    public async Task<int> EnsureBuiltAsync(string sourceDirectory, IProgress<string>? progress = null, CancellationToken cancellation = default)
        => await Task.Run(() => Build(sourceDirectory, progress, cancellation), cancellation);

    private int Build(string directory, IProgress<string>? progress, CancellationToken cancellation)
    {
        var files = Directory.GetFiles(directory, "*.txt").Where(f => !Path.GetFileName(f).StartsWith("00_")).Order().ToArray();
        if (files.Length == 0) throw new InvalidOperationException("No canon source files were found.");
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("v4|" + string.Join('|', files.Select(f => $"{Path.GetFileName(f)}:{new FileInfo(f).Length}:{File.GetLastWriteTimeUtc(f).Ticks}")))));
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        using var db = Open();
        using (var schema = db.CreateCommand())
        {
            schema.CommandText = "CREATE TABLE IF NOT EXISTS metadata(fingerprint TEXT); CREATE VIRTUAL TABLE IF NOT EXISTS passages USING fts5(id UNINDEXED, reference, body, source UNINDEXED, ai UNINDEXED, url UNINDEXED, tokenize='unicode61 remove_diacritics 2');";
            schema.ExecuteNonQuery();
        }
        using (var check = db.CreateCommand())
        {
            check.CommandText = "SELECT fingerprint FROM metadata LIMIT 1";
            if ((string?)check.ExecuteScalar() == fingerprint) return Count(db);
        }
        using var transaction = db.BeginTransaction();
        using (var clear = db.CreateCommand()) { clear.Transaction = transaction; clear.CommandText = "DELETE FROM passages; DELETE FROM metadata;"; clear.ExecuteNonQuery(); }
        using var insert = db.CreateCommand(); insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO passages(id,reference,body,source,ai,url) VALUES($id,$ref,$body,$source,$ai,$url)";
        foreach (var name in new[] { "$id", "$ref", "$body", "$source", "$ai", "$url" }) insert.Parameters.AddWithValue(name, "");
        var count = 0;
        foreach (var file in files)
        {
            cancellation.ThrowIfCancellationRequested();
            progress?.Report($"Reading {Path.GetFileName(file)}");
            foreach (var passage in ReadPassages(file))
            {
                cancellation.ThrowIfCancellationRequested();
                insert.Parameters["$id"].Value = passage.Id; insert.Parameters["$ref"].Value = passage.Reference;
                insert.Parameters["$body"].Value = passage.Text; insert.Parameters["$source"].Value = passage.Source;
                insert.Parameters["$ai"].Value = passage.AiAssisted ? "1" : "0"; insert.Parameters["$url"].Value = passage.Url ?? "";
                insert.ExecuteNonQuery(); count++;
            }
        }
        using var meta = db.CreateCommand(); meta.Transaction = transaction;
        meta.CommandText = "INSERT INTO metadata VALUES($value)"; meta.Parameters.AddWithValue("$value", fingerprint); meta.ExecuteNonQuery();
        transaction.Commit(); return count;
    }

    private static int Count(SqliteConnection db) { using var c = db.CreateCommand(); c.CommandText = "SELECT count(*) FROM passages"; return Convert.ToInt32(c.ExecuteScalar()); }

    public static IEnumerable<Passage> ReadPassages(string file)
    {
        var legacyAi = Path.GetFileName(file).StartsWith("Bilingual_", StringComparison.Ordinal);
        var ai = legacyAi;
        string reference = Path.GetFileNameWithoutExtension(file), section = "";
        string? url = null;
        var buffer = new StringBuilder(); var chunk = 0; var active = false;
        Passage Flush()
        {
            var text = buffer.ToString().Trim(); buffer.Clear();
            var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFileName(file) + "|" + chunk++ + "|" + reference))).Substring(0, 16);
            return new(id, string.IsNullOrEmpty(section) ? reference : reference + " — " + section, text, Path.GetFileName(file), ai, url);
        }
        foreach (var line in File.ReadLines(file, Encoding.UTF8))
        {
            if (!active && line.StartsWith("Part ") && line.Contains(" of ")) { active = true; continue; }
            if (line.StartsWith("===== ") && line.EndsWith(" ====="))
            {
                if (buffer.Length > 0) yield return Flush();
                reference = line[6..^6]; section = ""; active = true;
                ai = legacyAi || reference.EndsWith(" | AI-ASSISTED ENGLISH", StringComparison.Ordinal);
                var match = Regex.Match(reference, @"https://suttacentral\.net/[^\s|]+");
                url = match.Success ? match.Value : ai ? "https://epitaka.org/en/canon" : null;
                continue;
            }
            // A part may begin in the middle of a book. Its content still remains searchable.
            if (!active && (line.StartsWith('[') || line.StartsWith('>') || line.StartsWith('#') || line.StartsWith('<'))) active = true;
            if (!active) continue;
            if (buffer.Length == 0 && string.IsNullOrWhiteSpace(line)) continue;
            if (buffer.Length > 1400 && (string.IsNullOrWhiteSpace(line) || line.StartsWith('['))) yield return Flush();
            if (line.StartsWith("## ") || line.StartsWith("### ") || line.StartsWith("*[VRI page")) section = line.Trim('#', '*', ' ');
            buffer.AppendLine(line);
            if (buffer.Length > 2400) yield return Flush();
        }
        if (buffer.Length > 0) yield return Flush();
    }

    public static string BuildQuery(string question)
    {
        var stop = new HashSet<string>("what how does about tell could would please explain have with this that from there their which when where into they them your want know buddhism theravada teachings teaching".Split(' '));
        var terms = Regex.Matches(question.ToLowerInvariant().Normalize(NormalizationForm.FormD), @"[\p{L}\p{Mn}\d]+").Select(m => Regex.Replace(m.Value, @"\p{Mn}", "")).Where(t => t.Length > 2 && !stop.Contains(t)).Distinct().Take(18).ToList();
        // A small transparent glossary helps English questions find the canon's varying vocabulary.
        var aliases = new Dictionary<string, string[]> { ["mindfulness"] = ["satipatthana", "mindful"], ["meditation"] = ["jhana", "breath"], ["suffering"] = ["dukkha", "suffering"], ["self"] = ["anatta", "self"], ["karma"] = ["kamma", "deeds"], ["loving"] = ["metta", "kindness"], ["anger"] = ["hatred", "anger"], ["impermanence"] = ["anicca", "impermanent"], ["dependent"] = ["origination", "causation"] };
        foreach (var term in terms.ToArray()) if (aliases.TryGetValue(term, out var extra)) terms.AddRange(extra);
        return string.Join(" OR ", terms.Distinct().Select(t => '"' + t + '"'));
    }

    public List<Passage> Search(string question, bool humanOnly = false, int limit = 8)
    {
        var query = BuildQuery(question); if (string.IsNullOrEmpty(query)) return [];
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id,reference,body,source,ai,url FROM passages WHERE passages MATCH $query " + (humanOnly ? "AND ai='0' " : "") + "ORDER BY bm25(passages,0,3,1,0,0,0) * CASE WHEN ai='0' THEN 1.25 ELSE 1 END LIMIT $limit";
        cmd.Parameters.AddWithValue("$query", query); cmd.Parameters.AddWithValue("$limit", limit * 4);
        using var reader = cmd.ExecuteReader(); var results = new List<Passage>(); var perReference = new Dictionary<string, int>();
        while (reader.Read() && results.Count < limit)
        {
            var reference = reader.GetString(1); var key = reference.Split('|')[0].Trim();
            if (perReference.GetValueOrDefault(key) >= 2) continue;
            perReference[key] = perReference.GetValueOrDefault(key) + 1;
            results.Add(new(reader.GetString(0), reference, reader.GetString(2), reader.GetString(3), reader.GetString(4) == "1", string.IsNullOrEmpty(reader.GetString(5)) ? null : reader.GetString(5)));
        }
        return results;
    }
}
