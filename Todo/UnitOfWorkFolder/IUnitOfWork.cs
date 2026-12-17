namespace Todo.UnitOfWorkFolder
{
    public interface IUnitOfWork
    {
       
            Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
        
    }
}
