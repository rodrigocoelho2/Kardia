using System.Net;
using System.Net.Mime;
using Kardia.Library.Validation;
using Kardia.WebApi.Extensions.Mvc;
using Kardia.WebApi.Extensions.Services;
using Kardia.WebApi.Features.Garmin.Models.DTOs;
using Kardia.WebApi.Features.Garmin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace Kardia.WebApi.Features.Garmin.Controllers;

/// <summary>The Garmin connection: a personal API key the owner made on Garmin Connect.</summary>
/// <param name="garminService">Garmin business logic.</param>
[Authorize]
[Route("garmin")]
[ApiController]
[Produces(MediaTypeNames.Application.Json)]
[ProducesErrorResponseType(typeof(ApiValidationProblemDetails))]
[ProducesResponseType((int)HttpStatusCode.NotFound)]
[ProducesResponseType((int)HttpStatusCode.Unauthorized)]
internal sealed class GarminController(IGarminService garminService) : InternalControllerBase
{
    /// <summary>Gets the connection (the key's last characters only).</summary>
    /// <param name="userId">The account.</param>
    /// <returns>The connection.</returns>
    [HttpGet]
    [ProducesResponseType<GarminDTO>((int)HttpStatusCode.OK)]
    [SwaggerOperation(Summary = "GarminGet", OperationId = "GarminGet")]
    public async Task<ActionResult<GarminDTO>> GarminGetAsync(string userId) => (await garminService.GetAsync(userId)).ToActionResult();

    /// <summary>Connects Garmin or replaces the key, after asking Garmin about it.</summary>
    /// <param name="request">The account and key.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The connection.</returns>
    [HttpPost]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType<GarminDTO>((int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [SwaggerOperation(Summary = "GarminConnect", OperationId = "GarminConnect")]
    public async Task<ActionResult<GarminDTO>> GarminConnectAsync([FromBody] GarminConnectRequest request, CancellationToken cancellationToken) =>
        (await garminService.ConnectAsync(request, cancellationToken)).ToActionResult();

    /// <summary>Reads Garmin now (in the background).</summary>
    /// <param name="userId">The account.</param>
    /// <returns>The connection.</returns>
    [HttpPost("sync")]
    [ProducesResponseType<GarminDTO>((int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [SwaggerOperation(Summary = "GarminSync", OperationId = "GarminSync")]
    public async Task<ActionResult<GarminDTO>> GarminSyncAsync(string userId) => (await garminService.SyncAsync(userId)).ToActionResult();

    /// <summary>Forgets the key; the days already in stay.</summary>
    /// <param name="userId">The account.</param>
    /// <returns>The connection.</returns>
    [HttpDelete]
    [ProducesResponseType<GarminDTO>((int)HttpStatusCode.OK)]
    [SwaggerOperation(Summary = "GarminDisconnect", OperationId = "GarminDisconnect")]
    public async Task<ActionResult<GarminDTO>> GarminDisconnectAsync(string userId) => (await garminService.DisconnectAsync(userId)).ToActionResult();
}
