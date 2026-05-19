using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;
using Dataverse.EntityFrameworkCore.Save.Batch;

namespace Dataverse.EntityFrameworkCore.Save;

internal class ODataWriteProvider : IDataverseWriteProvider
{
    public async Task<int> SaveChangesAsync(DataverseDbContext context, CancellationToken cancellationToken)
    {
        var loggingOptions = context.GetService<ILoggingOptions>();
        if (!context.ChangeTracker.HasChanges()) return 0;

        using var httpClient = context.CreateHttpClient();
        var batchId = Guid.NewGuid();
        var baseAddress = httpClient.BaseAddress?.ToString() ?? "";

        Log(context, DataverseEventId.CreatingBatchRequest,
            $"Context '{context.GetType().Name}' started creating batch request for saving changes.");

        var builder = new BatchContentBuilder();
        var batchContent = builder.Build(batchId, baseAddress, context.ChangeTracker, context.Model);

        if (batchContent is null) return 0;

        Log(context, DataverseEventId.SendingBatchRequest,
            loggingOptions.IsSensitiveDataLoggingEnabled
                ? $"Context '{context.GetType().Name}' is sending the following batch request:\n{batchContent}"
                : $"Context '{context.GetType().Name}' is sending a batch request. Consider using 'DbContextOptionsBuilder.EnableSensitiveDataLogging' to see all values.");

        var response = await httpClient.PostAsync(
            "$batch",
            new StringContent(batchContent, Encoding.UTF8, new MediaTypeHeaderValue("multipart/mixed")
            {
                Parameters = { new NameValueHeaderValue("boundary", $"batch_{batchId}") }
            }), cancellationToken);

        if (!response.IsSuccessStatusCode)
            await ThrowOnBatchFailure(context, response, loggingOptions, cancellationToken);

        Log(context, DataverseEventId.BatchRequestSucceeded,
            loggingOptions.IsSensitiveDataLoggingEnabled
                ? $"Context '{context.GetType().Name}' successfully completed batch request for saving changes.\n{await response.Content.ReadAsStringAsync(cancellationToken)}"
                : $"Context '{context.GetType().Name}' successfully completed batch request for saving changes.");

        context.ChangeTracker.AcceptAllChanges();
        return -1;
    }

    private static void Log(DataverseDbContext context, DataverseEventId eventId, string message)
    {
        var logger = context.GetService<IDbContextLogger>();
        var loggingOptions = context.GetService<ILoggingOptions>();
        logger.Log(
            new EventData(
                new DataverseEventDefinition(loggingOptions,
                    new EventId((int)eventId, typeof(DataverseEventId).FullName),
                    LogLevel.Debug,
                    $"{nameof(DataverseEventId)}.{eventId}"),
                (_, _) => message
            )
        );
    }

    private static async Task ThrowOnBatchFailure(
        DataverseDbContext context,
        HttpResponseMessage response,
        ILoggingOptions loggingOptions,
        CancellationToken ct)
    {
        Log(context, DataverseEventId.BatchRequestFailed,
            loggingOptions.IsSensitiveDataLoggingEnabled
                ? $"'{context.GetType().Name}' batch request for saving changes has failed.\n{await response.Content.ReadAsStringAsync(ct)}"
                : $"'{context.GetType().Name}' batch request for saving changes has failed.");

        string message;
        try
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            var jsonIndex = body.IndexOf('{');
            if (jsonIndex >= 0)
            {
                var jsonLine = body[jsonIndex..].Split("\r\n")[0];
                var json = JsonSerializer.Deserialize<JsonObject>(jsonLine);
                message = json?["error"]?["message"]?.GetValue<string>() ?? "Unknown error | EFCore.Dataverse";
            }
            else
            {
                message = body;
            }
        }
        catch
        {
            message = await response.Content.ReadAsStringAsync(ct);
        }
        throw new DbUpdateException(message);
    }
}
