namespace RiverBooks.Reporting;

internal interface ITopSellingBooksReportService
{
  Task<TopBooksByMonthReport> ReachInSqlQueryAsync(int month, int year);
}
