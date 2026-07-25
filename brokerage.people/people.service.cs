using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using MongoDB.Driver;
using brokerage.Contract;

namespace brokerage.people;

public class PeopleService
{
    private readonly IMongoDatabase _db;
    private readonly IMongoCollection<ContactProfile> _contactsCollection;

    public PeopleService(IMongoDatabase db)
    {
        _db = db;
        _contactsCollection = _db.GetCollection<ContactProfile>("contacts");
    }

    public async Task<List<ContactProfile>> GetAllContactsAsync(string? brokerId)
    {
        // If a brokerId is provided, filter down to their client list; otherwise return all
        if (!string.IsNullOrEmpty(brokerId))
        {
            return await _contactsCollection.Find(c => c.AssignedBrokerId == brokerId).ToListAsync();
        }
        return await _contactsCollection.Find(_ => true).ToListAsync();
    }

    public async Task<ContactProfile?> GetContactByIdAsync(string id)
    {
        return await _contactsCollection.Find(c => c.Id == id).FirstOrDefaultAsync();
    }

    public async Task<IResult> CreateContactAsync(ContactProfile contact)
    {
        // Check for unique phone or internal custom account constraints if needed
        var exists = await _contactsCollection.Find(c => c.Email == contact.Email).AnyAsync();
        if (exists) return Results.BadRequest("Contact record with this email already exists.");

        contact.CreatedAt = DateTime.UtcNow;
        await _contactsCollection.InsertOneAsync(contact);
        return Results.Created($"/api/people/{contact.Id}", contact);
    }

    public async Task<IResult> AssignBrokerToClientAsync(string contactId, string brokerId)
    {
        var update = Builders<ContactProfile>.Update.Set(c => c.AssignedBrokerId, brokerId);
        var result = await _contactsCollection.UpdateOneAsync(c => c.Id == contactId, update);

        if (result.MatchedCount == 0) return Results.NotFound("Contact record not found.");
        return Results.Ok(new { Message = $"Successfully assigned broker [{brokerId}] to contact client." });
    }
}