using Azure.AI.Projects.Models;

var function = new FunctionToolDefinition(
    name: "update_case",
    description: "Updates a support case's priority and status in Cosmos DB",
    parameters: """
    {
      "type":"object",
      "properties":{
        "case_id":{"type":"string"},
        "priority":{"type":"string"},
        "status":{"type":"string"}
      },
      "required":["case_id","priority","status"]
    }
    """
);