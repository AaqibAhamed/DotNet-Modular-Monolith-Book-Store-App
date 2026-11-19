using Ardalis.Result;

namespace RiverBooks.EmailSending.Integrations;

internal interface IQueueEmailsInOutboxService
{
    Task QueueEmailForSending(EmailOutboxEntity entity);
    Task<Result<EmailOutboxEntity>> GetUnprocessedEmailEntity();
}
