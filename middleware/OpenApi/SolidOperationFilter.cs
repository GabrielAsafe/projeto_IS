using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using DataRecordSOLID.Controllers;

namespace middleware.OpenApi;

public sealed class SolidOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var action = context.MethodInfo;
        if (action.DeclaringType == typeof(DataRecordController) &&
            action.Name == nameof(DataRecordController.Create))
        {
            if (operation.RequestBody is OpenApiRequestBody request &&
                request.Content?.TryGetValue("application/json", out var body) == true &&
                body is OpenApiMediaType json)
            {
                json.Schema = ChannelChild(false);
            }
            SetResponse(operation, "201", ChannelChild(true),
                "Created data-record or subscription, including its assigned name and creation time.");
            return;
        }

        if (context.ApiDescription.HttpMethod != "GET" || action.Name != "GetByName")
            return;

        Type? model = action.DeclaringType?.Name switch
        {
            "ApplicationController" => typeof(ApplicationSOLID.Application),
            "ChannelController" => typeof(ChannelSOLID.Channel),
            "DataRecordController" => typeof(DataRecordSOLID.DataRecord),
            "SubscriptionsController" => typeof(SubscriptionSOLID.Subscription),
            _ => null
        };
        if (model is null) return;

        var schema = new OpenApiSchema
        {
            OneOf = [
                context.SchemaGenerator.GenerateSchema(model, context.SchemaRepository),
                context.SchemaGenerator.GenerateSchema(typeof(string[]), context.SchemaRepository)
            ]
        };
        SetResponse(operation, "200", schema,
            "Returns the resource by default. With solid-discovery, returns matching paths or an empty array.");
    }

    private static void SetResponse(OpenApiOperation operation, string status,
        OpenApiSchema schema, string description)
    {
        if (operation.Responses is null ||
            !operation.Responses.TryGetValue(status, out var item) ||
            item is not OpenApiResponse response) return;

        response.Description = description;
        response.Content = new Dictionary<string, IOpenApiMediaType>()
        {
            ["application/json"] = new OpenApiMediaType { Schema = schema }
        };
    }

    // Distinct res-type values ensure exactly one schema matches each payload.
    private static OpenApiSchema ChannelChild(bool created) => new()
    {
        OneOf = [Child("data-record", created), Child("subscription", created)]
    };

    private static OpenApiSchema Child(string kind, bool created)
    {
        var properties = new Dictionary<string, IOpenApiSchema>
        {
            ["res-type"] = new OpenApiSchema
            {
                Type = JsonSchemaType.String, Enum = [JsonValue.Create(kind)!]
            },
            ["resource-name"] = new OpenApiSchema { Type = JsonSchemaType.String },
            ["dt-expiration"] = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Description = "ISO 8601 date-time or an empty string for no expiration."
            }
        };
        var required = new HashSet<string> { "res-type" };
        if (kind == "subscription")
        {
            properties["evt"] = new OpenApiSchema
            {
                Type = JsonSchemaType.Integer,
                Enum = [JsonValue.Create(1)!, JsonValue.Create(2)!],
                Description = "1 for creation, 2 for deletion."
            };
            properties["endpoint"] = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Description = "HTTP(S) callback URL or MQTT broker URI."
            };
            required.Add("evt");
            required.Add("endpoint");
        }
        else
        {
            properties["content-type"] = new OpenApiSchema { Type = JsonSchemaType.String };
            properties["content"] = new OpenApiSchema { Type = JsonSchemaType.String };
        }
        if (created)
        {
            properties["dt-creation"] = new OpenApiSchema { Type = JsonSchemaType.String };
            required.UnionWith(properties.Keys);
        }
        return new OpenApiSchema
        {
            Type = JsonSchemaType.Object, Properties = properties, Required = required
        };
    }
}
