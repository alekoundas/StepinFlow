using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Business.Tests.Cleanup
{
    /// <summary>How many rows each write took: whoever else saves meanwhile waits for one of them.</summary>
    internal sealed class WrittenRows : DbCommandInterceptor
    {
        /// <summary>As "DELETE Flows 1".</summary>
        public List<string> Writes { get; } = [];

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            string[] words = command.CommandText.Split(' ', '"');
            Writes.Add($"{words[0]} {words.First(x => x.EndsWith('s'))} {result}");

            return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
        }
    }
}
