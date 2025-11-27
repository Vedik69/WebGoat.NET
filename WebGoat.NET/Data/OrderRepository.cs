using WebGoatCore.Models;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Threading;

namespace WebGoatCore.Data
{
    public class OrderRepository
    {
        private DbParameter CreateParameter(DbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            return parameter;
        }
        private readonly NorthwindContext _context;
        private readonly CustomerRepository _customerRepository;

        public OrderRepository(NorthwindContext context, CustomerRepository customerRepository)
        {
            _context = context;
            _customerRepository = customerRepository;
        }

        public Order GetOrderById(int orderId)
        {
            return _context.Orders.Single(o => o.OrderId == orderId);
        }

        public int CreateOrder(Order order)
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("en-US");
            // These commented lines cause EF Core to do wierd things.
            // Instead, make the query manually.

            // order = _context.Orders.Add(order).Entity;
            // _context.SaveChanges();
            // return order.OrderId;

            // Parameterized SQL for order insert
            var orderInsertSql = "INSERT INTO Orders (" +
                "CustomerId, EmployeeId, OrderDate, RequiredDate, ShippedDate, ShipVia, Freight, ShipName, ShipAddress, " +
                "ShipCity, ShipRegion, ShipPostalCode, ShipCountry" +
                ") VALUES (" +
                "@CustomerId, @EmployeeId, @OrderDate, @RequiredDate, @ShippedDate, @ShipVia, @Freight, @ShipName, @ShipAddress, " +
                "@ShipCity, @ShipRegion, @ShipPostalCode, @ShipCountry);" +
                "SELECT last_insert_rowid();";

            using (var command = _context.Database.GetDbConnection().CreateCommand())
            {
                command.CommandText = orderInsertSql;
                command.Parameters.Add(CreateParameter(command, "@CustomerId", order.CustomerId));
                command.Parameters.Add(CreateParameter(command, "@EmployeeId", order.EmployeeId));
                command.Parameters.Add(CreateParameter(command, "@OrderDate", order.OrderDate.ToString("yyyy-MM-dd")));
                command.Parameters.Add(CreateParameter(command, "@RequiredDate", order.RequiredDate.ToString("yyyy-MM-dd")));
                command.Parameters.Add(CreateParameter(command, "@ShippedDate", 
                    order.ShippedDate.HasValue ? order.ShippedDate.Value.ToString("yyyy-MM-dd") : (object)DBNull.Value));
                command.Parameters.Add(CreateParameter(command, "@ShipVia", order.ShipVia));
                command.Parameters.Add(CreateParameter(command, "@Freight", order.Freight));
                command.Parameters.Add(CreateParameter(command, "@ShipName", order.ShipName));
                command.Parameters.Add(CreateParameter(command, "@ShipAddress", order.ShipAddress));
                command.Parameters.Add(CreateParameter(command, "@ShipCity", order.ShipCity));
                command.Parameters.Add(CreateParameter(command, "@ShipRegion", order.ShipRegion));
                command.Parameters.Add(CreateParameter(command, "@ShipPostalCode", order.ShipPostalCode));
                command.Parameters.Add(CreateParameter(command, "@ShipCountry", order.ShipCountry));
                _context.Database.OpenConnection();
                using var dataReader = command.ExecuteReader();
                dataReader.Read();
                order.OrderId = Convert.ToInt32(dataReader[0]);
            }

            // Parameterized inserts for OrderDetails
            foreach (var orderDetails in order.OrderDetails)
            {
                orderDetails.OrderId = order.OrderId;
                var detailInsertSql = "INSERT INTO OrderDetails (" +
                    "OrderId, ProductId, UnitPrice, Quantity, Discount" +
                    ") VALUES (@OrderId, @ProductId, @UnitPrice, @Quantity, @Discount);";
                using (var detailCommand = _context.Database.GetDbConnection().CreateCommand())
                {
                    detailCommand.CommandText = detailInsertSql;
                    detailCommand.Parameters.Add(CreateParameter(detailCommand, "@OrderId", orderDetails.OrderId));
                    detailCommand.Parameters.Add(CreateParameter(detailCommand, "@ProductId", orderDetails.ProductId));
                    detailCommand.Parameters.Add(CreateParameter(detailCommand, "@UnitPrice", orderDetails.UnitPrice));
                    detailCommand.Parameters.Add(CreateParameter(detailCommand, "@Quantity", orderDetails.Quantity));
                    detailCommand.Parameters.Add(CreateParameter(detailCommand, "@Discount", orderDetails.Discount));
                    _context.Database.OpenConnection();
                    detailCommand.ExecuteNonQuery();
                }
            }

            // Parameterized insert for Shipments (if any)
            if (order.Shipment != null)
            {
                var shipment = order.Shipment;
                shipment.OrderId = order.OrderId;
                var shipmentInsertSql = "INSERT INTO Shipments (" +
                    "OrderId, ShipperId, ShipmentDate, TrackingNumber" +
                    ") VALUES (@OrderId, @ShipperId, @ShipmentDate, @TrackingNumber);";
                using (var shipmentCommand = _context.Database.GetDbConnection().CreateCommand())
                {
                    shipmentCommand.CommandText = shipmentInsertSql;
                   shipmentCommand.Parameters.Add(CreateParameter(shipmentCommand, "@OrderId", shipment.OrderId));
                   shipmentCommand.Parameters.Add(CreateParameter(shipmentCommand, "@ShipperId", shipment.ShipperId));
                   shipmentCommand.Parameters.Add(CreateParameter(shipmentCommand, "@ShipmentDate", shipment.ShipmentDate.ToString("yyyy-MM-dd")));
                   shipmentCommand.Parameters.Add(CreateParameter(shipmentCommand, "@TrackingNumber", shipment.TrackingNumber));
                   _context.Database.OpenConnection();
                   shipmentCommand.ExecuteNonQuery();
               }
           }

           return order.OrderId;
        }

        public void CreateOrderPayment(int orderId, decimal amountPaid, string creditCardNumber, DateTime expirationDate, string approvalCode)
        {
            var orderPayment = new OrderPayment()
            {
                AmountPaid = Convert.ToDouble(amountPaid),
                CreditCardNumber = creditCardNumber,
                ApprovalCode = approvalCode,
                ExpirationDate = expirationDate,
                OrderId = orderId,
                PaymentDate = DateTime.Now
            };
            _context.OrderPayments.Add(orderPayment);
            _context.SaveChanges();
        }

        public ICollection<Order> GetAllOrdersByCustomerId(string customerId)
        {
            return _context.Orders
                .Where(o => o.CustomerId == customerId)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderId)
                .ToList();
        }
    }
}
