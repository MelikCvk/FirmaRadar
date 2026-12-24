using System.Data.Common;
using FirmaRadar.Helpers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FirmaRadar.Data
{
    /// <summary>SQLite'ın hazır LIKE/lower işlevleri Türkçe harfleri tanımaz; her bağlantıya kendi işlevimiz eklenir.</summary>
    public class SqliteFunctions : DbConnectionInterceptor
    {
        public static readonly SqliteFunctions Instance = new();

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) => Add(connection);

        public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            Add(connection);
            return Task.CompletedTask;
        }

        private static void Add(DbConnection connection) =>
            ((SqliteConnection)connection).CreateFunction<string?, string?>("katla", Text.Fold, isDeterministic: true);
    }
}
