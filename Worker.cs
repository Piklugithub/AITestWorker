using Newtonsoft.Json;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using AITestWorker.Models;
using AITestWorker.Services;

public class Worker : BackgroundService
{
    private readonly IConfiguration _config;
    private readonly IAIService _aiService;
    private readonly ILogger<Worker> _logger;
    private readonly HttpClient _httpClient;

    public Worker(
        IConfiguration config,
        IAIService aiService,
        ILogger<Worker> logger)
    {
        _config = config;
        _aiService = aiService;
        _logger = logger;

        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };

        _httpClient = new HttpClient(handler);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunAITests();
    }

    private async Task RunAITests()
    {
        try
        {
            var swaggerUrl = _config["ApiSettings:SwaggerUrl"];
            var baseUrl = _config["ApiSettings:BaseUrl"];

            _logger.LogInformation("Fetching Swagger...");
            var swaggerJson = await _httpClient.GetStringAsync(swaggerUrl);

            _logger.LogInformation("Generating test cases via AI...");
            var aiResponse = await _aiService.GenerateTestCases(swaggerJson);

            _logger.LogInformation("AI Raw Response:\n{Response}", aiResponse);

            var testCases = JsonConvert.DeserializeObject<List<TestCase>>(aiResponse);

            if (testCases == null || !testCases.Any())
            {
                _logger.LogWarning("No test cases generated.");
                return;
            }

            int passed = 0;
            int failed = 0;

            foreach (var test in testCases)
            {
                var endpoint = BuildEndpoint(test);
                var request = new HttpRequestMessage(
                    new HttpMethod(test.Method),
                    baseUrl + endpoint);

                if (test.Method.ToUpper() != "GET" && test.Body != null)
                {
                    if (test.ContentType?.ToLower() == "form")
                    {
                        request.Content = CreateFormContent(test.Body);
                    }
                    else
                    {
                        request.Content = JsonContent.Create(test.Body);
                    }
                }

                var response = await _httpClient.SendAsync(request);

                var actualStatus = (int)response.StatusCode;
                var isPassed = actualStatus == test.ExpectedStatus;

                if (isPassed) passed++;
                else failed++;

                _logger.LogInformation(
                    "Endpoint: {Endpoint} | Expected: {Expected} | Actual: {Actual} | Passed: {Passed}",
                    endpoint,
                    test.ExpectedStatus,
                    actualStatus,
                    isPassed);
            }

            _logger.LogInformation("=====================================");
            _logger.LogInformation("TOTAL TESTS: {Total}", testCases.Count);
            _logger.LogInformation("PASSED: {Passed}", passed);
            _logger.LogInformation("FAILED: {Failed}", failed);
            _logger.LogInformation("SUCCESS RATE: {Rate}%",
                (double)passed / testCases.Count * 100);
            _logger.LogInformation("=====================================");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI Test Execution Failed");
        }
    }

    // 🔹 Build endpoint dynamically (route + query)
    private string BuildEndpoint(TestCase test)
    {
        var endpoint = test.Endpoint;

        // Replace route parameters
        if (test.RouteParams != null)
        {
            foreach (var param in test.RouteParams)
            {
                endpoint = endpoint.Replace(
                    "{" + param.Key + "}",
                    param.Value?.ToString());
            }
        }

        // Add query parameters
        if (test.QueryParams != null && test.QueryParams.Any())
        {
            var queryString = string.Join("&",
                test.QueryParams.Select(q =>
                    $"{q.Key}={q.Value}"));

            endpoint += "?" + queryString;
        }

        return endpoint;
    }

    // 🔹 Create multipart/form-data dynamically
    private MultipartFormDataContent CreateFormContent(Dictionary<string, object> body)
    {
        var formContent = new MultipartFormDataContent();

        foreach (var item in body)
        {
            if (item.Value != null)
            {
                formContent.Add(
                    new StringContent(item.Value.ToString()),
                    item.Key);
            }
        }

        return formContent;
    }
}
