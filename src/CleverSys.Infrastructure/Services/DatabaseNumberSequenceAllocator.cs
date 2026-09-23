using System.Data;
using CleverSys.Application.Abstractions;
using CleverSys.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CleverSys.Infrastructure.Services;

public sealed class DatabaseNumberSequenceAllocator(AppDbContext context) : INumberSequenceAllocator
{
    public async Task<long> NextAsync(NumberSeries series, CancellationToken ct = default)
    {
        const string sql = """
            MERGE [DocumentNumberSequences] WITH (HOLDLOCK) AS target
            USING (VALUES (@series)) AS source ([Series])
            ON target.[Series] = source.[Series]
            WHEN MATCHED THEN
                UPDATE SET [CurrentValue] = target.[CurrentValue] + 1
            WHEN NOT MATCHED THEN
                INSERT ([Series], [CurrentValue]) VALUES (source.[Series], 1)
            OUTPUT INSERTED.[CurrentValue];
            """;

        var value = await ExecuteScalarAsync(sql, (int)series, ct);
        return value ?? throw new InvalidOperationException("تعذر زيادة رقم المستند.");
    }

    public async Task ResetAsync(CancellationToken ct = default)
    {
        const string sql = "UPDATE [DocumentNumberSequences] SET [CurrentValue] = 0;";
        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private async Task<long?> ExecuteScalarAsync(string sql, int series, CancellationToken ct)
    {
        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = sql;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@series";
            parameter.Value = series;
            command.Parameters.Add(parameter);

            var value = await command.ExecuteScalarAsync(ct);
            return value is null or DBNull ? null : Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}
