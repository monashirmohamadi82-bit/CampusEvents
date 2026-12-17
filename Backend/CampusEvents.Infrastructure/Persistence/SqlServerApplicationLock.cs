using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CampusEvents.Infrastructure.Persistence;

internal static class SqlServerApplicationLock
{
    public const string UserAdministrationResource =
        "CampusEvents.UserManagement.RoleChanges";

    public static async Task<bool> AcquireAsync(
        ApplicationDbContext dbContext,
        string resource,
        int timeoutMilliseconds,
        CancellationToken cancellationToken)
    {
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText =
            "DECLARE @result int; " +
            "EXEC @result = sys.sp_getapplock " +
            "@Resource = @resource, @LockMode = 'Exclusive', " +
            "@LockOwner = 'Transaction', @LockTimeout = @lockTimeout; " +
            "SELECT @result;";

        var resourceParameter = command.CreateParameter();
        resourceParameter.ParameterName = "@resource";
        resourceParameter.DbType = DbType.String;
        resourceParameter.Value = resource;
        command.Parameters.Add(resourceParameter);

        var timeoutParameter = command.CreateParameter();
        timeoutParameter.ParameterName = "@lockTimeout";
        timeoutParameter.DbType = DbType.Int32;
        timeoutParameter.Value = timeoutMilliseconds;
        command.Parameters.Add(timeoutParameter);

        var result = Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken));
        return result >= 0;
    }
}
