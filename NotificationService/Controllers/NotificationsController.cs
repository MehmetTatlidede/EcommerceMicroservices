using Microsoft.AspNetCore.Mvc;
using NotificationService.Repositories;

namespace NotificationService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class NotificationsController(INotificationRepository repository) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await repository.GetAllAsync(ct));

    [HttpGet("order/{orderId:guid}")]
    public async Task<IActionResult> GetByOrder(Guid orderId, CancellationToken ct)
        => Ok(await repository.GetByOrderIdAsync(orderId, ct));
}
