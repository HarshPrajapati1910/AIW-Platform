using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;

namespace AIW.Application.Services
{
    public class OrderProcessingService
    {
        // Issue 1 (Security): Hardcoded secret key
        private readonly string _apiKey = "AIW-SECRET-KEY-9988-PROD-UNENCRYPTED";
        private readonly AppDbContext _context;

        public OrderProcessingService(AppDbContext context)
        {
            _context = context;
        }

        // Issue 2 (Security): SQL Injection vulnerability with unvalidated raw query
        public Order GetOrderRaw(string userProvidedInput)
        {
            using (var connection = new SqlConnection("Server=myServerAddress;Database=myDataBase;User Id=myUsername;Password=myPassword;"))
            {
                connection.Open();
                var command = new SqlCommand("SELECT * FROM Orders WHERE CustomerId = '" + userProvidedInput + "'", connection);
                var reader = command.ExecuteReader();
                // ...
            }
            return null;
        }

        // Issue 3 (Performance): Missing AsNoTracking() on read-only LINQ query causing memory bloat & tracking overhead
        // Issue 4 (Architecture): Missing CancellationToken in public async API
        public async Task<List<Order>> GetAllOrdersAsync()
        {
            return await _context.Orders.ToList(); // Missing AsNoTracking and missing async ToListAsync()
        }

        // Issue 5 (Architecture): Blocking async call (.Result) causing thread starvation & deadlock hazard
        public Order GetLatestOrder()
        {
            var task = _context.Orders.FirstOrDefaultAsync();
            return task.Result; // Sync over async anti-pattern
        }
    }
}

