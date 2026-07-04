using Microsoft.Azure.Cosmos;

string endpointUri = Environment.GetEnvironmentVariable("COSMOS_ENDPOINT") ?? "<your-endpoint>";
string primaryKey = Environment.GetEnvironmentVariable("COSMOS_PRIMARY_KEY") ?? "<your-primary-key>";

CosmosClient client = new CosmosClient(endpointUri, primaryKey);
Container container = client.GetContainer("CaseDB", "Cases");

// Example: query all open cases
var query = container.GetItemQueryIterator<dynamic>(
    "SELECT * FROM c WHERE c.status != 'Resolved'");
while (query.HasMoreResults)
{
    var response = await query.ReadNextAsync();
    foreach (var item in response)
        Console.WriteLine($"{item.id}: {item.title} ({item.priority})");
}