using FastEndpoints;

namespace RiverBooks.Reporting.ReportEndpoints;

internal class TopSalesByMonthRequest
{
  [Microsoft.AspNetCore.Mvc.FromQuery]
  public int Month { get; set; }

  [Microsoft.AspNetCore.Mvc.FromQuery]
  public int Year { get; set; }
}

public class TopSalesByMonthResponse
{
  public TopBooksByMonthReport Report { get; set; } = default!;

}

internal class TopSalesByMonth : Endpoint<TopSalesByMonthRequest, TopSalesByMonthResponse>
{
  private readonly ITopSellingBooksReportService _reportService;

  public TopSalesByMonth(ITopSellingBooksReportService reportService)
  {
    _reportService = reportService;
  }

  public override void Configure()
  {
    Get("/topsales");
    AllowAnonymous(); // TODO: lock down
  }

  public override async Task HandleAsync(TopSalesByMonthRequest request, CancellationToken ct = default)
  {
    var report = await _reportService.ReachInSqlQueryAsync(request.Month, request.Year);

    var response = new TopSalesByMonthResponse { Report = report };

    await Send.OkAsync(response, ct);
  }

}



