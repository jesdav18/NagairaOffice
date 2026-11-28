namespace Nagaira.Office.Tests.Persistence;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("NAGAIRA_TEST_POSTGRES")))
        {
            Skip = "Configure NAGAIRA_TEST_POSTGRES para una base aislada cuyo nombre termine en _tests y aplique V002 manualmente.";
        }
    }
}
