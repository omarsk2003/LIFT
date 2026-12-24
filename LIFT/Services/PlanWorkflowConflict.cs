using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

internal static class PlanWorkflowConflict
{
    public static bool IsDeadlock(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is SqlException { Number: 1205 }) return true;
        return false;
    }
    public static bool IsConcurrency(Exception error)
    {
        // SQL Server's execution strategy may wrap a deadlock in InvalidOperationException.
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is DbUpdateConcurrencyException or SqlException { Number: 1205 or 2601 or 2627 or 3960 }) return true;
        return false;
    }
}
