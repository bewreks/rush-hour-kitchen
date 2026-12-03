using System;
using System.Threading;
using System.Threading.Tasks;
using RHK.Campaign.Contracts;

namespace RHK.Tests.G4
{
    internal sealed class MemoryCampaignRepository : ISaveRepository
    {
        public string Primary, Backup;
        public int Reads, Writes;
        public bool FailWrites, FailRead, HoldRead, HoldWrite, CommitBeforeAcknowledgement;
        public string PendingPrimary, PendingBackup;
        public CancellationToken LastToken;
        public TaskCompletionSource<SaveReadResult> Reading;
        public TaskCompletionSource<SaveWriteResult> Writing;
        public Task<SaveReadResult> ReadAsync(CancellationToken token)
        {
            Reads++; LastToken=token;
            if(HoldRead){Reading=new TaskCompletionSource<SaveReadResult>();return Reading.Task;}
            return Task.FromResult(new SaveReadResult(!FailRead,Primary,Backup,FailRead?"QA read denied":null));
        }
        public Task<SaveWriteResult> WriteAsync(string primary,string backup,CancellationToken token)
        {
            Writes++; LastToken=token;
            if(FailWrites)return Task.FromResult(new SaveWriteResult(false,"QA quota denied"));
            if(HoldWrite)
            {
                PendingPrimary=primary;PendingBackup=backup;Writing=new TaskCompletionSource<SaveWriteResult>();
                if(CommitBeforeAcknowledgement)Commit(primary,backup);
                return Writing.Task;
            }
            Commit(primary,backup);return Task.FromResult(new SaveWriteResult(true));
        }
        public void CompleteWrite(bool success=true)
        {
            if(success&&!CommitBeforeAcknowledgement)Commit(PendingPrimary,PendingBackup);
            Writing.SetResult(new SaveWriteResult(success,success?null:"QA delayed failure"));
        }
        private void Commit(string primary,string backup){Primary=primary;if(backup!=null)Backup=backup;}
    }
}
