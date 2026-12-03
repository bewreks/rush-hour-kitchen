using System;
using System.Threading;
using System.Threading.Tasks;
using RHK.Campaign.Contracts;

namespace RHK.Persistence
{
    /// <summary>Each write must replace one complete key atomically or throw, retaining its old value.</summary>
    public interface ICampaignTextStorage
    {
        string Read(string key);
        void Write(string key, string value);
    }
    public sealed class CampaignSaveRepository : ISaveRepository
    {
        private readonly ICampaignTextStorage storage;
        public CampaignSaveRepository(ICampaignTextStorage storage)
        { this.storage = storage ?? throw new ArgumentNullException(nameof(storage)); }
        public Task<SaveReadResult> ReadAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<SaveReadResult>(cancellationToken);
            string primary = null, backup = null;
            try
            {
                primary = storage.Read("primary");
                backup = storage.Read("backup");
                return Task.FromResult(new SaveReadResult(true, primary, backup));
            }
            catch (Exception exception)
            { return Task.FromResult(new SaveReadResult(false, primary, backup, exception.GetType().Name + ": " + exception.Message)); }
        }
        public Task<SaveWriteResult> WriteAsync(string primary, string backup, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<SaveWriteResult>(cancellationToken);
            if (string.IsNullOrEmpty(primary)) return Task.FromResult(new SaveWriteResult(false, "Missing primary payload."));
            try
            {
                // The caller supplies only a previously validated, successfully committed source.
                // Never promote whatever bytes happen to be in the primary key.
                if (backup != null) storage.Write("backup", backup);
                if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<SaveWriteResult>(cancellationToken);
                storage.Write("primary", primary);
                // Once primary is committed, cancellation cannot turn success into an uncommitted outcome.
                return Task.FromResult(new SaveWriteResult(true));
            }
            catch (Exception exception)
            { return Task.FromResult(new SaveWriteResult(false, exception.GetType().Name + ": " + exception.Message)); }
        }
    }
}
