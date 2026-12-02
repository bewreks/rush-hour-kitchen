using RHK.Core;
using RHK.Staff.Contracts;

namespace RHK.Staff
{
    public sealed class ChefAgent
    {
        public ChefDefinition Definition { get; }
        public ChefAssignment Assignment { get; }
        public Cell Position { get; private set; }
        public long TaskId { get; private set; }
        public ChefAgent(ChefDefinition definition,ChefAssignment assignment) { Definition=definition;Assignment=assignment;Position=assignment.Spawn; }
        public bool TryClaim(long taskId) { if(TaskId!=0||taskId<=0)return false;TaskId=taskId;return true; }
        public bool Move(long taskId,Cell cell) { if(TaskId!=taskId||taskId==0)return false;Position=cell;return true; }
        public bool Release(long taskId) { if(TaskId!=taskId||taskId==0)return false;TaskId=0;return true; }
    }
}
