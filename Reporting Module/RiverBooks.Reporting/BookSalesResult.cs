using System.Text.Json.Serialization;

namespace RiverBooks.Reporting.ReportEndpoints;

public record BookSalesResult(
//[property: JsonPropertyName("id")] //To keep JSON contract with 'íd' instead 'BookId', annotate the positional record parameter
  Guid BookId,
  string Title,
  string Author,
  int Units,
  decimal Sales)
{
  private BookSalesResult() : this(default!, default!, default!, default!, default!) { }
}


