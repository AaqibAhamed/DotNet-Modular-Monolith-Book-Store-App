namespace RiverBooks.Reporting.ReportEndpoints;

internal class TopSalesByMonthRequest
{
    [Microsoft.AspNetCore.Mvc.FromQuery]
    public int Month { get; set; }

    [Microsoft.AspNetCore.Mvc.FromQuery]
    public int Year { get; set; }
}



