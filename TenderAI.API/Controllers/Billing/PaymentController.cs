using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.DTOs;
using TenderAI.Core.Services;

namespace TenderAI.API.Controllers.Billing
{
    [ApiController]
    [Route("api/payments")]
    public class PaymentController : ControllerBase
    {
        private readonly PaymentService _payments;

        public PaymentController(PaymentService payments)
        {
            _payments = payments;
        }

        [Authorize]
        [HttpPost("yookassa/create")]
        public async Task<ActionResult<CreateYookassaPaymentResponse>> CreateYookassaPayment(
            CancellationToken cancellationToken)
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            var result = await _payments.CreateProPaymentAsync(userId, cancellationToken);
            return Ok(result);
        }

        [Authorize]
        [HttpGet("{paymentId:guid}/status")]
        public async Task<ActionResult<PaymentStatusResponse>> GetStatus(Guid paymentId)
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            var status = await _payments.GetStatusAsync(userId, paymentId);
            return status == null ? NotFound() : Ok(status);
        }

        [AllowAnonymous]
        [HttpPost("yookassa/webhook")]
        public async Task<IActionResult> YookassaWebhook(CancellationToken cancellationToken)
        {
            using var reader = new StreamReader(Request.Body);
            var rawJson = await reader.ReadToEndAsync(cancellationToken);
            await _payments.HandleYookassaWebhookAsync(rawJson, cancellationToken);
            return Ok();
        }
    }
}
