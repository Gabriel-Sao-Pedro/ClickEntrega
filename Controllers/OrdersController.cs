using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClickEntrega.Data;
using ClickEntrega.Models;
using ClickEntrega.Services;

namespace ClickEntrega.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class OrdersController : ControllerBase
    {
        private readonly ClickEntregaContext _context;
        private readonly IMessageBusService _messageBus;

        public OrdersController(ClickEntregaContext context, IMessageBusService messageBus)
        {
            _context = context;
            _messageBus = messageBus;
        }

        [HttpGet]
        [Authorize(Roles = "admin")]
        public async Task<ActionResult<IEnumerable<Order>>> GetOrder([FromQuery] int? companyId)
        {
            companyId = User.GetCompanyId();
            var query = _context.Order
                .Include(o => o.Client)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Include(o => o.Delivery!)
                    .ThenInclude(d => d.Courier)
                .Include(o => o.Payment)
                .AsQueryable();

            if (companyId.HasValue)
            {
                query = query.Where(o => o.CompanyId == companyId);
            }

            return Ok(await query.ToListAsync());
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Order>> GetOrder(int id)
        {
            var order = await _context.Order
                .Include(o => o.Client)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Include(o => o.Delivery!)
                    .ThenInclude(d => d.Courier)
                .Include(o => o.Payment)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound();
            }

            if (User.IsInRole("admin"))
            {
                if (order.CompanyId != User.GetCompanyId())
                {
                    return Forbid();
                }
            }
            else if (User.IsInRole("client") && order.ClientId != User.GetClientId())
            {
                return Forbid();
            }

            return Ok(order);
        }

        [HttpGet("Client/{clientId}")]
        [Authorize(Roles = "client")]
        public async Task<ActionResult<IEnumerable<Order>>> GetOrdersByClientId(int clientId)
        {
            if (User.GetClientId() != clientId)
            {
                return Forbid();
            }

            return Ok(await _context.Order
                .Where(o => o.ClientId == clientId)
                .Include(o => o.Client)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Include(o => o.Delivery!)
                    .ThenInclude(d => d.Courier)
                .Include(o => o.Payment)
                .Include(o => o.Review)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync());
        }

        [HttpPost]
        [Authorize(Roles = "client")]
        public async Task<ActionResult<Order>> PostOrder(Order order)
        {
            if (User.GetClientId() != order.ClientId)
            {
                return Forbid();
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            order.OrderDate = DateTime.Now;
            order.Status = OrderStatus.Pending;
            
            decimal total = 0;
            int? companyId = null;

            foreach(var item in order.Items)
            {
                var product = await _context.Product.FindAsync(item.ProductId);
                if(product != null)
                {
                    if(product.StockQuantity < item.Quantity)
                    {
                        await transaction.RollbackAsync();
                        return BadRequest($"Estoque insuficiente para o produto {product.Name}. Restam apenas {product.StockQuantity}.");
                    }

                    product.StockQuantity -= item.Quantity;

                    if(item.UnitPrice == 0) item.UnitPrice = product.Price;
                    
                    total += item.UnitPrice * item.Quantity;
                    
                    if(companyId == null) companyId = product.CompanyId;
                    else if(companyId != product.CompanyId)
                    {
                    }
                }
            }

            if(order.TotalAmount == 0) order.TotalAmount = total;
            if(order.CompanyId == 0 && companyId.HasValue) order.CompanyId = companyId.Value;

            if(order.Delivery == null)
            {
                 order.Delivery = new Delivery 
                 { 
                     Status = DeliveryStatus.Pending,
                     Address = "Endereço do Cliente"
                 };
            }

            if(order.Payment == null)
            {
                 order.Payment = new Payment 
                 { 
                     Status = PaymentStatus.Pending,
                     Method = PaymentMethod.CreditCard,
                     Amount = total,
                     Order = order
                 };
            }
            else
            {
                // Garantir que o pagamento recebido está ligado ao pedido e com valores consistentes
                order.Payment.Status = PaymentStatus.Pending;
                order.Payment.Amount = total;
                order.Payment.Order = order;
            }


            _context.Order.Add(order);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            _messageBus.PublishOrderNotification(order.Id, order.ClientId, $"Novo pedido criado: {order.Id} - Valor: {order.TotalAmount}", order.Status.ToString());

            return CreatedAtAction("GetOrder", new { id = order.Id }, order);
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> DeleteOrder(int id)
        {
            var order = await _context.Order.FindAsync(id);
            if (order == null)
            {
                return NotFound();
            }

            if (order.CompanyId != User.GetCompanyId())
            {
                return Forbid();
            }

            _context.Order.Remove(order);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [HttpPut("{id}/Status")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] ClickEntrega.Models.DTOs.UpdateOrderStatusDto dto)
        {
            var order = await _context.Order.FindAsync(id);
            if (order == null)
            {
                return NotFound();
            }

            if (order.CompanyId != User.GetCompanyId())
            {
                return Forbid();
            }

            order.Status = dto.Status;
            
            if (!string.IsNullOrEmpty(dto.RejectionReason))
            {
                order.RejectionReason = dto.RejectionReason;
            }

            if (dto.EstimatedDeliveryTime.HasValue)
            {
                order.EstimatedDeliveryTime = dto.EstimatedDeliveryTime;
            }

            await _context.SaveChangesAsync();
            
            string friendlyStatus = GetFriendlyStatusName(dto.Status);
            _messageBus.PublishOrderNotification(order.Id, order.ClientId, $"Status do pedido: {friendlyStatus}", dto.Status.ToString());

            return NoContent();
        }

        private string GetFriendlyStatusName(OrderStatus status)
        {
            return status switch
            {
                OrderStatus.Pending => "Pendente",
                OrderStatus.Confirmed => "Confirmado",
                OrderStatus.Preparation => "Em Preparo",
                OrderStatus.ReadyForDelivery => "Pronto para Entrega",
                OrderStatus.OutForDelivery => "Saiu para Entrega",
                OrderStatus.Delivered => "Entregue",
                OrderStatus.Cancelled => "Cancelado",
                OrderStatus.Problem => "Problema",
                _ => status.ToString()
            };
        }

        private bool OrderExists(int id)
        {
            return _context.Order.Any(e => e.Id == id);
        }
    }
}
