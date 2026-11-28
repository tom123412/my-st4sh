using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MyStash.CoreApi.Data;

internal sealed class MyStashDbContextFactory : IDesignTimeDbContextFactory<MyStashDbContext>
{
    public MyStashDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<MyStashDbContext>();
        optionsBuilder.UseSqlServer("Server=localhost;Database=MyStashDesign;Trusted_Connection=True;TrustServerCertificate=True;");

        return new MyStashDbContext(optionsBuilder.Options);
    }
}