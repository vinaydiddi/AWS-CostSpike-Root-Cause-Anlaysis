using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

public class IndexModel : PageModel
{
    private readonly RootCauseApiClient _client;

    public List<RootCauseApiClient.RootCauseDto> RootCauses { get; private set; } = new();
    public List<RootCauseApiClient.RootCauseDto> PaginatedRootCauses { get; private set; } = new();

    [BindProperty(SupportsGet = true)]
    public DateOnly? From { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateOnly? To { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? AccountId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Team { get; set; }

    [BindProperty(SupportsGet = true)]
    public int CurrentPage { get; set; } = 1;

    public int PageSize { get; set; } = 20;
    public int TotalPages { get; set; }
    public int TotalRecords { get; set; }

    public IndexModel(RootCauseApiClient client)
    {
        _client = client;
    }

    public async Task OnGet()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = From ?? today.AddDays(-7);
        var to = To ?? today;

        RootCauses = await _client.GetRootCausesAsync(from, to, AccountId, Team);
        TotalRecords = RootCauses.Count;
        TotalPages = (int)Math.Ceiling(TotalRecords / (double)PageSize);
        
        // Ensure page is within bounds
        if (CurrentPage < 1) CurrentPage = 1;
        if (CurrentPage > TotalPages && TotalPages > 0) CurrentPage = TotalPages;

        // Paginate results
        PaginatedRootCauses = RootCauses
            .OrderByDescending(r => r.Delta)
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();
    }
}
