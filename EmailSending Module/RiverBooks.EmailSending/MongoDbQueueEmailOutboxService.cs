using Ardalis.Result;
using MongoDB.Driver;

namespace RiverBooks.EmailSending.Integrations;

internal class MongoDbQueueEmailOutboxService : IQueueEmailsInOutboxService
{
    private readonly IMongoCollection<EmailOutboxEntity> _emailCollection;

    public MongoDbQueueEmailOutboxService(IMongoCollection<EmailOutboxEntity> emailCollection)
    {
        _emailCollection = emailCollection;
    }

    public async Task<Result<EmailOutboxEntity>> GetUnprocessedEmailEntity()
    {
        var filter = Builders<EmailOutboxEntity>.Filter.Eq(entity => entity.DateTimeUtcProcessed, null);

        var unsentEmailEntity = await _emailCollection
                              .Find(filter)
                              .FirstOrDefaultAsync();

        if (unsentEmailEntity == null) return Result.NotFound();

        return unsentEmailEntity;
    }

    public async Task QueueEmailForSending(EmailOutboxEntity entity)
    {
        await _emailCollection.InsertOneAsync(entity);
    }
}
