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
    public class NotificationsController : ControllerBase
    {
        private readonly ClickEntregaContext _context;
        private readonly IMessageBusService _messageBus;

        public NotificationsController(ClickEntregaContext context, IMessageBusService messageBus)
        {
            _context = context;
            _messageBus = messageBus;
        }

        [HttpGet("Client/{clientId}")]
        [Authorize(Roles = "client")]
        public async Task<ActionResult<IEnumerable<Notification>>> GetClientNotifications(int clientId)
        {
            if (User.GetClientId() != clientId)
            {
                return Forbid();
            }

            try
            {
                return await _context.Notification
                    .Where(n => n.ClientId == clientId)
                    .OrderByDescending(n => n.CreatedAt)
                    .ToListAsync();
            }
            catch (Exception)
            {
                return StatusCode(500, "Erro interno ao buscar notificações.");
            }
        }

        [HttpPost]
        [Authorize(Roles = "admin")]
        public async Task<ActionResult<Notification>> PostNotification(Notification notification)
        {
            if (notification.Id == 0)
            {
                _messageBus.PublishOrderNotification(
                    notification.OrderId ?? 0,
                    notification.ClientId,
                    notification.Message
                );
                
                return Ok(new { message = "Notificação enviada para processamento" });
            }
            else
            {
                _context.Notification.Add(notification);
                await _context.SaveChangesAsync();
                return CreatedAtAction("GetClientNotifications", new { clientId = notification.ClientId }, notification);
            }
        }

        [HttpPut("{id}/Read")]
        [Authorize(Roles = "client")]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var notification = await _context.Notification.FindAsync(id);
            if (notification == null)
            {
                return NotFound();
            }

            if (notification.ClientId != User.GetClientId())
            {
                return Forbid();
            }

            notification.IsRead = true;
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
