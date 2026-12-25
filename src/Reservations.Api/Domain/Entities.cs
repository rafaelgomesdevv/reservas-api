namespace Reservations.Api.Domain;

public class Restaurant
{
    public int Id { get; set; }
    public required string Name { get; set; }

    /// <summary>IANA id, e.g. "Europe/Lisbon". Opening hours are expressed in this time zone.</summary>
    public required string TimeZoneId { get; set; }

    public TimeOnly OpensAt { get; set; }

    /// <summary>When earlier than <see cref="OpensAt"/>, the restaurant closes on the following day.</summary>
    public TimeOnly ClosesAt { get; set; }

    /// <summary>How long a table is held for each reservation.</summary>
    public int ReservationMinutes { get; set; }

    public List<Table> Tables { get; } = [];
}

public class Table
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;
    public int Number { get; set; }
    public int Capacity { get; set; }
}

public class Customer
{
    public int Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Stored in lower case so that uniqueness ignores casing.</summary>
    public required string Email { get; set; }

    public string? Phone { get; set; }
}

/// <summary>A login. Customers also have a <see cref="Domain.Customer"/>; staff belong to one restaurant.</summary>
public class User
{
    public int Id { get; set; }

    /// <summary>Stored in lower case so that uniqueness ignores casing.</summary>
    public required string Email { get; set; }

    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? RestaurantId { get; set; }
    public Restaurant? Restaurant { get; set; }
}

public enum UserRole
{
    Customer,
    Staff,
    Admin
}

public class Reservation
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public Table Table { get; set; } = null!;
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public DateTimeOffset StartsAt { get; set; }

    /// <summary>Exclusive: another reservation may start at this exact moment.</summary>
    public DateTimeOffset EndsAt { get; set; }

    public int PartySize { get; set; }
    public ReservationStatus Status { get; set; }
}

public enum ReservationStatus
{
    Confirmed,
    Cancelled
}
