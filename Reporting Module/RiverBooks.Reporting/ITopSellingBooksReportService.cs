namespace RiverBooks.Reporting.ReportEndpoints;

internal interface ITopSellingBooksReportService
{
  Task<TopBooksByMonthReport> ReachInSqlQueryAsync(int month, int year);
}
