namespace RiverBooks.EmailSending;

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

public class EmailOutboxEntity
{
  // MongoDB.Driver 3 requires an explicit GUID representation - This tells the driver to serialize the GUID using BSON’s standard UUID format
  [BsonGuidRepresentation(GuidRepresentation.Standard)]
  public Guid Id { get; set; } = Guid.NewGuid();
  public string To { get; set; } = string.Empty;
  public string From { get; set; } = string.Empty;
  public string Subject { get; set; } = string.Empty;
  public string Body { get; set; } = string.Empty;
  public DateTime? DateTimeUtcProcessed { get; set; } = null!;
}
