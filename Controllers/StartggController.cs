using System.IdentityModel.Tokens.Jwt;
using melee_tracker_capstone.DTOs;
using melee_tracker_capstone.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace melee_tracker_capstone.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StartggController : ControllerBase
    {
        private readonly StartggSyncService _syncService;

        public StartggController(StartggSyncService syncService)
        {
            _syncService = syncService;
        }

        [HttpPost("link")]
        [Authorize]
        public async Task<IActionResult> Link(LinkStartggRequest request)
        {
            var userIdClaim = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (userIdClaim == null) return Unauthorized();

            var player = await _syncService.LinkAsync(Guid.Parse(userIdClaim), request.ProfileUrl);
            if (player == null) return BadRequest("Couldn't find that start.gg profile.");

            return Ok(new { playerId = player.Id, gamerTag = player.GamerTag });
        }

        [HttpPost("sync")]
        [Authorize]
        public async Task<IActionResult> Sync()
        {
            var userIdClaim = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (userIdClaim == null) return Unauthorized();

            try
            {
                var result = await _syncService.SyncAsync(Guid.Parse(userIdClaim));
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}