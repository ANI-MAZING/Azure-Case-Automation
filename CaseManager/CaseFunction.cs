using Microsoft.Azure.Cosmos;

public class CaseFunctions
{
    private readonly Container _container;

    public CaseFunctions(Container container)
    {
        _container = container;
    }

    public async Task<string> UpdateCase(
        string case_id,
        string priority,
        string status)
    {
        // TODO:
        // Query the case
        // Update priority
        // Update status
        // Upsert back into Cosmos

        return $"Updated {case_id}";
    }
}