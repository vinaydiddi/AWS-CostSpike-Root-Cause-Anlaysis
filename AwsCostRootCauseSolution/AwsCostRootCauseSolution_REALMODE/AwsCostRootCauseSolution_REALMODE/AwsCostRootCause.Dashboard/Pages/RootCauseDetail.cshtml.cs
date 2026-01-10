using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

public class RootCauseDetailModel : PageModel
{
    private readonly RootCauseApiClient _client;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;

    [BindProperty(SupportsGet = true)]
    public int Id { get; set; }

    public RootCauseApiClient.RootCauseDto? RootCause { get; private set; }

    public string? StatusMessage { get; private set; }

    public RootCauseDetailModel(
        RootCauseApiClient client,
        IHttpClientFactory httpClientFactory,
        IConfiguration config)
    {
        _client = client;
        _httpClientFactory = httpClientFactory;
        _config = config;
    }

    public async Task<IActionResult> OnGet()
    {
        RootCause = await _client.GetByIdAsync(Id);
        if (RootCause == null) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostApplyFixAsync()
    {
        RootCause = await _client.GetByIdAsync(Id);
        if (RootCause == null) return NotFound();

        var apiBase = _config["RootCauseApi:BaseUrl"]!;
        var http = _httpClientFactory.CreateClient();
        http.BaseAddress = new Uri(apiBase);

        var payload = new
        {
            rootCauseId = Id,
            requestedBy = User?.Identity?.Name ?? "dashboard-user",
            note = "Requested fix via dashboard"
        };

        var resp = await http.PostAsJsonAsync("api/remediation/requests", payload);
        resp.EnsureSuccessStatusCode();

        StatusMessage = "Fix request submitted for approval (demo only).";
        return Page();
    }
}
