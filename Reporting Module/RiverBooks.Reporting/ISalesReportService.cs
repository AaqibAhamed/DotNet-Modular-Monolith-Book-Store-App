namespace RiverBooks.Reporting.ReportEndpoints;

internal interface ISalesReportService
{
  Task<TopBooksByMonthReport> GetTopBooksByMonthReportAsync(int month, int year);

}

