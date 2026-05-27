using Microsoft.AspNetCore.Mvc;
using Passkey.Api.Application.DTOs;
using Passkey.Api.Application.Interfaces;

namespace Passkey.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PasskeyController(IPasskeyService passkey) : ControllerBase
{
    [HttpPost("attestation/options")]   // Step 1 of registration
    public async Task<ActionResult<RegistrationOptionsResult>> BeginRegistration(
        [FromBody] BeginRegistrationRequest req, CancellationToken ct)
        => Ok(await passkey.BeginRegistrationAsync(req, ct));
    
    [HttpPost("attestation/result")]    // Step 2 of registration
    public async Task<ActionResult<AuthTokenResult>> CompleteRegistration(
        [FromBody] CompleteRegistrationRequest req, CancellationToken ct)
        => Ok(await passkey.CompleteRegistrationAsync(req, ct));

    [HttpPost("assertion/options")]     // Step 1 of login
    public async Task<ActionResult<AssertionOptionsResult>> BeginAuthentication(
        [FromBody] BeginAuthenticationRequest req, CancellationToken ct)
        => Ok(await passkey.BeginAuthenticationAsync(req, ct));

    
    [HttpPost("assertion/result")]      // Step 2 of login
    public async Task<ActionResult<AuthTokenResult>> CompleteAuthentication(
        [FromBody] CompleteAuthenticationRequest req, CancellationToken ct)
        => Ok(await passkey.CompleteAuthenticationAsync(req, ct));
}