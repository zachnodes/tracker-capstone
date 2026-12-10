using melee_tracker_capstone.DTOs;
using melee_tracker_capstone.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;

namespace melee_tracker_capstone.Controllers
{
    // Every endpoint here is admin-only. Anyone else gets a 403 before these methods run.
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminController : ControllerBase
    {
        private readonly AdminService _adminService;

        public AdminController(AdminService adminService)
        {
            _adminService = adminService;
        }

        // ── Users ──

        [HttpGet("users")]
        public async Task<IActionResult> GetUsers()
        {
            return Ok(await _adminService.GetUsersAsync());
        }

        [HttpDelete("users/{id}")]
        public async Task<IActionResult> DeleteUser(Guid id)
        {
            var currentUserId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (currentUserId == id.ToString())
                return BadRequest(new { message = "You can't delete your own account from the admin page." });

            var deleted = await _adminService.DeleteUserAsync(id);
            return deleted ? NoContent() : NotFound();
        }

        // ── Sets ──

        [HttpGet("sets")]
        public async Task<IActionResult> GetSets()
        {
            return Ok(await _adminService.GetSetsAsync());
        }

        [HttpPut("sets/{id}")]
        public async Task<IActionResult> UpdateSet(Guid id, UpdateSetRequest request)
        {
            var error = SetService.ValidateSet(request.OpponentTag, request.ScoreUser, request.ScoreOpponent, request.Result);
            if (error != null)
                return BadRequest(new { message = error });

            var updated = await _adminService.UpdateSetAsync(id, request);
            return updated ? NoContent() : NotFound();
        }

        [HttpDelete("sets/{id}")]
        public async Task<IActionResult> DeleteSet(Guid id)
        {
            var deleted = await _adminService.DeleteSetAsync(id);
            return deleted ? NoContent() : NotFound();
        }

        // ── Replays ──

        [HttpGet("replays")]
        public async Task<IActionResult> GetReplays()
        {
            return Ok(await _adminService.GetReplaysAsync());
        }

        [HttpDelete("replays/{id}")]
        public async Task<IActionResult> DeleteReplay(Guid id)
        {
            var deleted = await _adminService.DeleteReplayAsync(id);
            return deleted ? NoContent() : NotFound();
        }
    }
}
