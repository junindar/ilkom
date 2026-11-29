using System.Globalization;
using System.Text.Json;
using AzureFoundry.DocAssistant.Core.Extraction;
using AzureFoundry.DocAssistant.Core.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace AzureFoundry.DocAssistant.Infrastructure.Storage;

public sealed class SqliteDocumentStore : IDocumentStore, IDisposable
{

    private const int _schemaVersion = 2;

    private const string _migrateToV2 = """
    ALTER TABLE documents ADD COLUMN kind INTEGER NULL;
    ALTER TABLE documents ADD COLUMN schema_version INTEGER NULL;
    ALTER TABLE documents ADD COLUMN data_json TEXT NULL;
    ALTER TABLE documents ADD COLUMN original_data_json TEXT NULL;
    ALTER TABLE documents ADD COLUMN document_date TEXT NULL;
    ALTER TABLE documents ADD COLUMN total TEXT NULL;
    ALTER TABLE documents ADD COLUMN party TEXT NULL;
    CREATE INDEX IF NOT EXISTS ix_documents_document_date ON documents (document_date);
    """;

    private const string _timestampFormat = "yyyy-MM-dd HH:mm:ss";

    private const string _schema = """
        CREATE TABLE IF NOT EXISTS documents (
            id         TEXT PRIMARY KEY,
            title      TEXT NOT NULL,
            type       INTEGER NOT NULL,
            timestamp  TEXT NOT NULL,
            status     INTEGER NOT NULL,
            text       TEXT NULL,
            media_type TEXT NULL,
            file_name  TEXT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_documents_timestamp ON documents (timestamp DESC);
        """;

    // FIX 1: dulu cuma 6 kolom ("id, title, type, timestamp, status, text").
    // Sekarang mencakup ketujuh kolom baru dari migrasi Part 2, dengan urutan
    // yang persis dicocokkan oleh indeks-indeks di Map().
    private const string _documentColumns =
        "id, title, type, timestamp, status, text, kind, data_json, original_data_json, document_date, total, party, file_name";

    private readonly string _fileFolder;
    private readonly string _connectionString;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private volatile bool _isInitialized;

    public SqliteDocumentStore(IOptions<StorageOptions> options)
    {
        Folder = string.IsNullOrWhiteSpace(options.Value.Folder)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DocAssistant")
            : options.Value.Folder;

        _fileFolder = Path.Combine(Folder, "files");

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(Folder, "docassistant.db"),
        }.ToString();
    }

    public string Folder { get; }

    public Task<Document> CreateAsync(
        string title,
        DocumentType type,
        byte[] file,
        string mediaType,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);

        return Protect(async () =>
        {
            var id = "doc-" + Guid.NewGuid().ToString("N")[..8];
            var fileName = id + GetExtension(mediaType);

            var timestamp = DateTime.Now;
            timestamp = timestamp.AddTicks(
                -(timestamp.Ticks % TimeSpan.TicksPerSecond));

            await using var connection = await OpenAsync(ct);

            var filePath = Path.Combine(_fileFolder, fileName);
            await File.WriteAllBytesAsync(filePath, file, ct);

            try
            {
                await using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO documents
                        (id, title, type, timestamp, status, text, media_type, file_name)
                    VALUES
                        (@id, @title, @type, @timestamp, @status, NULL, @mediaType, @fileName)
                    """;

                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.AddWithValue("@title", title);
                cmd.Parameters.AddWithValue("@type", (int)type);
                cmd.Parameters.AddWithValue("@timestamp",
                    timestamp.ToString(_timestampFormat, CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@status", (int)DocumentStatus.Unread);
                cmd.Parameters.AddWithValue("@mediaType", mediaType);
                cmd.Parameters.AddWithValue("@fileName", fileName);

                await cmd.ExecuteNonQueryAsync(ct);
            }
            catch
            {
                File.Delete(filePath);
                throw;
            }

            return new Document(
                id,
                title,
                type,
                timestamp,
                DocumentStatus.Unread,
                null);
        });
    }

    public Task<Document?> GetAsync(
        string id,
        CancellationToken ct = default) =>
        Protect(async () =>
        {
            await using var connection = await OpenAsync(ct);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText =
                $"SELECT {_documentColumns} FROM documents WHERE id = @id";
            cmd.Parameters.AddWithValue("@id", id);

            await using var reader = await cmd.ExecuteReaderAsync(ct);

            return await reader.ReadAsync(ct)
                ? Map(reader)
                : null;
        });

    public Task<IReadOnlyList<Document>> ListAsync(
        DocumentType? type,
        int max,
        CancellationToken ct = default) =>
        Protect(async () =>
        {
            await using var connection = await OpenAsync(ct);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = $"""
                SELECT {_documentColumns}
                FROM documents
                WHERE (@type IS NULL OR type = @type)
                ORDER BY timestamp DESC, id
                LIMIT @max
                """;

            cmd.Parameters.AddWithValue(
                "@type",
                type is null ? DBNull.Value : (int)type.Value);

            cmd.Parameters.AddWithValue(
                "@max",
                Math.Clamp(max, 1, 500));

            var results = new List<Document>();

            await using var reader = await cmd.ExecuteReaderAsync(ct);

            while (await reader.ReadAsync(ct))
            {
                results.Add(Map(reader));
            }

            return (IReadOnlyList<Document>)results;
        });

    public Task SaveTextAsync(
        string id,
        string text,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(text);

        return Protect(async () =>
        {
            await using var connection = await OpenAsync(ct);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText =
                "UPDATE documents SET text = @text, status = @status WHERE id = @id";

            cmd.Parameters.AddWithValue("@text", text);
            cmd.Parameters.AddWithValue("@status", (int)DocumentStatus.Ready);
            cmd.Parameters.AddWithValue("@id", id);

            await cmd.ExecuteNonQueryAsync(ct);

            return true;
        });
    }

    public Task<DocumentFile?> GetFileAsync(
        string id,
        CancellationToken ct = default) =>
        Protect(async () =>
        {
            await using var connection = await OpenAsync(ct);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText =
                "SELECT file_name, media_type FROM documents WHERE id = @id";

            cmd.Parameters.AddWithValue("@id", id);

            await using var reader = await cmd.ExecuteReaderAsync(ct);

            if (!await reader.ReadAsync(ct) ||
                reader.IsDBNull(0) ||
                reader.IsDBNull(1))
            {
                return null;
            }

            var path = Path.Combine(
                _fileFolder,
                Path.GetFileName(reader.GetString(0)));

            return File.Exists(path)
                ? new DocumentFile(
                    await File.ReadAllBytesAsync(path, ct),
                    reader.GetString(1))
                : null;
        });

    public Task DeleteAsync(
        string id,
        CancellationToken ct = default) =>
        Protect(async () =>
        {
            await using var connection = await OpenAsync(ct);

            string? fileName = null;

            await using (var find = connection.CreateCommand())
            {
                find.CommandText =
                    "SELECT file_name FROM documents WHERE id = @id";

                find.Parameters.AddWithValue("@id", id);

                if (await find.ExecuteScalarAsync(ct) is string name)
                {
                    fileName = name;
                }
            }

            await using (var delete = connection.CreateCommand())
            {
                delete.CommandText =
                    "DELETE FROM documents WHERE id = @id";

                delete.Parameters.AddWithValue("@id", id);

                await delete.ExecuteNonQueryAsync(ct);
            }

            if (fileName is not null)
            {
                File.Delete(
                    Path.Combine(
                        _fileFolder,
                        Path.GetFileName(fileName)));
            }

            return true;
        });


    public void Dispose() => _initializationLock.Dispose();

    public Task SaveExtractionAsync(string id, ExtractionResult result, CancellationToken ct = default) =>
    Protect(async () =>
    {
        var json = JsonSerializer.Serialize(result.Data);
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE documents
            SET kind = @kind, schema_version = @schema, data_json = @data, original_data_json = @data,
                document_date = @date, total = @total, party = @party, status = @status,
                title = CASE WHEN @title IS NULL OR TRIM(@title) = '' THEN title ELSE @title END
            WHERE id = @id
            """;
        cmd.Parameters.AddWithValue("@kind", (int)result.docClassification);
        cmd.Parameters.AddWithValue("@schema", result.SchemaVersion);
        cmd.Parameters.AddWithValue("@data", json);
        FillSummary(cmd, result.Summary);
        cmd.Parameters.AddWithValue("@status", (int)result.Status);
        cmd.Parameters.AddWithValue("@title", (object?)result.Summary.Title ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync(ct);
        return true;
    });

    public Task SaveCorrectionAsync(string id, DocumentData data, DocumentSummary summary, DocumentStatus status, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(summary);

        return Protect(async () =>
        {
            await using var connection = await OpenAsync(ct);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
            UPDATE documents
            SET data_json = @data, document_date = @date, total = @total, party = @party, status = @status
            WHERE id = @id
            """;
            cmd.Parameters.AddWithValue("@data", JsonSerializer.Serialize(data));
            FillSummary(cmd, summary);
            cmd.Parameters.AddWithValue("@status", (int)status);
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync(ct);
            return true;
        });
    }

    public Task ChangeStatusAsync(string id, DocumentStatus status, CancellationToken ct = default) => Protect(async () =>
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE documents SET status = @status WHERE id = @id";
        cmd.Parameters.AddWithValue("@status", (int)status);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync(ct);
        return true;
    });

    // FIX 2: skema tabelnya menamai kolom file "file_name", bukan "file".
    // SELECT dan UPDATE di bawah ini sebelumnya memakai "file" dan akan gagal
    // dengan SqliteException "no such column: file".
    public Task DeleteFileAsync(string id, CancellationToken ct = default) => Protect(async () =>
    {
        await using var connection = await OpenAsync(ct);

        string? fileName = null;
        await using (var find = connection.CreateCommand())
        {
            find.CommandText = "SELECT file_name FROM documents WHERE id = @id";
            find.Parameters.AddWithValue("@id", id);
            if (await find.ExecuteScalarAsync(ct) is string name)
            {
                fileName = name;
            }
        }

        // Database updated first: if deleting the file fails, the worst case is an orphaned file,
        // not a row that points at a file that's gone.
        await using (var change = connection.CreateCommand())
        {
            change.CommandText = "UPDATE documents SET file_name = NULL WHERE id = @id";
            change.Parameters.AddWithValue("@id", id);
            await change.ExecuteNonQueryAsync(ct);
        }

        if (fileName is not null)
        {
            File.Delete(Path.Combine(_fileFolder, Path.GetFileName(fileName)));
        }

        return true;
    });

    // ---- Internal ----

    private static async Task<T> Protect<T>(Func<Task<T>> work)
    {
        try
        {
            return await work();
        }
        catch (Exception ex)
            when (ex is SqliteException
                   or IOException
                   or UnauthorizedAccessException)
        {
            throw new StorageException(
                "Document storage error: " + ex.Message,
                ex);
        }
    }

    private static async Task Protect(Func<Task<bool>> work) =>
        await Protect<bool>(work);

    private async Task<SqliteConnection> OpenAsync(
        CancellationToken ct)
    {
        await InitializeAsync(ct);

        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(ct);

        return connection;
    }

    private async Task InitializeAsync(CancellationToken ct)
    {
        if (_isInitialized)
        {
            return;
        }

        await _initializationLock.WaitAsync(ct);

        try
        {
            if (_isInitialized)
            {
                return;
            }

            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(_fileFolder);

            await using var connection =
                new SqliteConnection(_connectionString);

            await connection.OpenAsync(ct);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = _schema;

            await cmd.ExecuteNonQueryAsync(ct);
            await ApplyMigrationAsync(connection, ct);
            _isInitialized = true;
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    private static async Task ApplyMigrationAsync(SqliteConnection connection, CancellationToken ct)
    {
        long version;
        await using (var read = connection.CreateCommand())
        {
            read.CommandText = "PRAGMA user_version";
            version = Convert.ToInt64(await read.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
        }

        if (version >= _schemaVersion)
        {
            return;
        }

        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct);
        await using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = transaction;

            if (version < 2)
            {
                cmd.CommandText = _migrateToV2;
                await cmd.ExecuteNonQueryAsync(ct);
            }

            // PRAGMA does not accept parameters; the value is our own constant, not user input.
            cmd.CommandText = $"PRAGMA user_version = {_schemaVersion}";
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await transaction.CommitAsync(ct);
    }

    // FIX 1 (continued): Map() sekarang membaca ketujuh kolom baru lewat indeks 6-11,
    // dan file_name (indeks 12) untuk HasFile, sesuai urutan di _documentColumns.
    private static Document Map(SqliteDataReader r)
    {
        DocumentClassification? docClassification = r.IsDBNull(6) ? null : (DocumentClassification)r.GetInt32(6);
        var title = r.GetString(1);

        return new Document(
            Id: r.GetString(0),
            Title: title,
            Type: (DocumentType)r.GetInt32(2),
            Time: DateTime.ParseExact(r.GetString(3), _timestampFormat, CultureInfo.InvariantCulture),
            Status: (DocumentStatus)r.GetInt32(4),
            Text: r.IsDBNull(5) ? null : r.GetString(5),
            docClassification: docClassification,
            Data: ParseStoredData(r, 7),
            OriginalData: ParseStoredData(r, 8),
            Summary: docClassification is null ? null : new DocumentSummary(
                title,
                !r.IsDBNull(9) && ValueNormalizer.TryParseDate(r.GetString(9), out var date) ? date : null,
                !r.IsDBNull(10) && ValueNormalizer.TryParseNumber(r.GetString(10), out var total) ? total : null,
                r.IsDBNull(11) ? null : r.GetString(11)),
            HasFile: !r.IsDBNull(12));
    }

    private static DocumentData? ParseStoredData(SqliteDataReader r, int index)
    {
        if (r.IsDBNull(index))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<DocumentData>(r.GetString(index));
        }
        catch (JsonException)
        {
            // One corrupted row should not break the entire history; the document can be re-extracted.
            return null;
        }
    }

    private static string GetExtension(string mediaType) =>
        mediaType.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            "image/jpeg" or "image/jpg" => ".jpg",
            _ => ".bin",
        };

    private static void FillSummary(SqliteCommand cmd, DocumentSummary summary)
    {
        cmd.Parameters.AddWithValue("@date", summary.Date is { } d ? ValueNormalizer.FormatDate(d) : DBNull.Value);
        cmd.Parameters.AddWithValue("@total", summary.Total is { } total ? ValueNormalizer.FormatCanonical(total) : DBNull.Value);
        cmd.Parameters.AddWithValue("@party", (object?)summary.Party ?? DBNull.Value);
    }
}
