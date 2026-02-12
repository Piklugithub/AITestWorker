using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;
using System;
using System.ClientModel;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AITestWorker.Services
{
    public class OpenAIService : IAIService
    {
        private readonly string _endpoint;
        private readonly string _apiKey;
        private readonly string _deploymentName;
        private readonly HttpClient _httpClient;

        public OpenAIService(IConfiguration config, HttpClient httpClient)
        {
            var section = config.GetSection("AzureOpenAI");
            _httpClient = httpClient;
            _endpoint = section.GetValue<string>("Endpoint");
            _apiKey = section.GetValue<string>("ApiKey");
            _deploymentName = section.GetValue<string>("DeploymentName");

            if (string.IsNullOrWhiteSpace(_endpoint))
                throw new Exception("AzureOpenAI Endpoint is missing in configuration.");

            if (string.IsNullOrWhiteSpace(_apiKey))
                throw new Exception("AzureOpenAI ApiKey is missing in configuration.");

            if (string.IsNullOrWhiteSpace(_deploymentName))
                throw new Exception("AzureOpenAI DeploymentName is missing in configuration.");
        }

        //public async Task<string> GenerateTestCases(string swaggerJson)
        //{
        //    var options = new OpenAIClientOptions
        //    {
        //        Endpoint = new Uri(_endpoint),               
        //    };          
        //    var client = new OpenAIClient(new ApiKeyCredential(_apiKey), options);

        //    // IMPORTANT: Use deployment name (NOT model name)
        //    var chatClient = client.GetChatClient(_deploymentName);

        //    var prompt = $@"
        //    Based on this OpenAPI specification,
        //    generate positive and negative API test cases.

        //    Return JSON array:
        //    [
        //      {{
        //        ""endpoint"": """",
        //        ""method"": """",
        //        ""payload"": {{}},
        //        ""expectedStatus"": 200
        //      }}
        //    ]

        //    Swagger:
        //    {swaggerJson}
        //    ";

        //    var completion = await chatClient.CompleteChatAsync(prompt);

        //    return completion.Value.Content[0].Text;
        //}
        public async Task<string> GenerateTestCases(string swaggerJson)
        {
            var apiVersion = "2025-01-01-preview";

            var url = $"{_endpoint}openai/deployments/{_deploymentName}/chat/completions?api-version={apiVersion}";

            var strictPrompt = $@"
            You are an automated API testing engine.

            Generate comprehensive API test cases from the provided Swagger specification.

            IMPORTANT EXECUTION RULES:

            1. Generate test cases for ALL available endpoints.
            2. Maintain logical execution order.
            3. If both Register and Login APIs exist:
               - First generate a Register test case.
               - Then generate a Login test case.
               - The Login test must reuse EXACTLY the same Email and Password used in the Register test.
            4. After Register/Login tests, continue generating test cases for all remaining endpoints.
            5. Do NOT skip any endpoint defined in Swagger.

            GENERAL RULES:
            - Return ONLY a valid JSON array.
            - Do NOT include explanations.
            - Do NOT include markdown.
            - Do NOT include text before or after JSON.
            - Generate positive test cases (expectedStatus 200).
            - Use realistic demo values.

            Each test case must follow this exact structure:

            [
              {{
                ""endpoint"": ""/api/example/{{id}}"",
                ""method"": ""GET"",
                ""contentType"": ""json"",
                ""routeParams"": {{ ""id"": 1 }},
                ""queryParams"": {{}},
                ""body"": null,
                ""expectedStatus"": 200
              }}
            ]

            Technical Rules:
            - If parameter is part of URL (like {{id}}), put it in routeParams.
            - If parameter is query string, put it in queryParams.
            - If endpoint uses [FromBody], put values in body and set contentType = ""json"".
            - If endpoint uses [FromForm], put values in body and set contentType = ""form"".
            - If GET method, body must be null.

            Swagger:
            {swaggerJson}
            ";




            var requestBody = new
            {
                messages = new[]
                {
            new
            {
                role = "user",
                content = strictPrompt
            }
        },
                temperature = 0.2, // lower = more structured
                max_tokens = 1200
            };

            var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("api-key", _apiKey);
            request.Content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(requestBody),
                Encoding.UTF8,
                "application/json"
            );

            var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception($"Azure OpenAI Error: {response.StatusCode} - {error}");
            }

            var responseContent = await response.Content.ReadAsStringAsync();
            var jsonDoc = JsonDocument.Parse(responseContent);

            return jsonDoc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();
        }

    }
}
