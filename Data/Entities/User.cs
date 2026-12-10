using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace melee_tracker_capstone.Data.Entities;

[Table("users")]
[Index("Email", Name = "users_email_key", IsUnique = true)]
public partial class User
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("email")]
    [StringLength(255)]
    public string Email { get; set; } = null!;

    [Column("password_hash")]
    [StringLength(255)]
    public string PasswordHash { get; set; } = null!;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; }

    [Column("startgg_player_id")]
    [StringLength(100)]
    public string? StartggPlayerId { get; set; }

    [Column("startgg_last_synced_at")]
    public DateTime? StartggLastSyncedAt { get; set; }

    [Column("role")]
    [StringLength(20)]
    public string Role { get; set; } = "User";

    [Column("connect_code")]
    [StringLength(20)]
    public string? ConnectCode { get; set; }

    [InverseProperty("User")]
    public virtual ICollection<Opponent> Opponents { get; set; } = new List<Opponent>();

    [InverseProperty("User")]
    public virtual PlayerProfile? PlayerProfile { get; set; }

    [InverseProperty("User")]
    public virtual ICollection<Replay> Replays { get; set; } = new List<Replay>();

    [InverseProperty("User")]
    public virtual ICollection<Set> Sets { get; set; } = new List<Set>();

    [InverseProperty("User")]
    public virtual ICollection<Tournament> Tournaments { get; set; } = new List<Tournament>();
}
