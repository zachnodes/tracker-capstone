using System.Net.Http.Headers;
using System.Net.Http.Json;
using melee_tracker_capstone.DTOs;

namespace melee_tracker_capstone.Services;

public class StartggClient
{
    private readonly HttpClient _http;

    public StartggClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        _http.BaseAddress = new Uri("https://api.start.gg/gql/alpha");
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", config["Startgg:ApiToken"]);
    }

    private async Task<T> QueryAsync<T>(string query, object variables)
    {
        var response = await _http.PostAsJsonAsync("", new { query, variables });
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<GqlResponse<T>>();
        if (body.Data == null)
            throw new InvalidOperationException("start.gg returned no data.");
        return body.Data;
    }

    public async Task<PlayerRef?> GetPlayerBySlugAsync(string slug)
    {
        const string query = @"
            query($slug: String!) {
              user(slug: $slug) { player { id gamerTag } }
            }";

        var data = await QueryAsync<UserData>(query, new { slug });
        return data.User?.Player;
    }

    public async Task<List<SetNode>> GetAllSetsAsync(long playerId)
    {
        const string query = @"
            query($playerId: ID!, $page: Int!, $perPage: Int!) {
              player(id: $playerId) {
                sets(page: $page, perPage: $perPage) {
                  pageInfo { totalPages }
                  nodes {
                    id
                    fullRoundText
                    completedAt
                    event {
                      videogame { id }
                      tournament { id name startAt }
                    }
                    slots {
                      entrant {
                        id
                        participants { player { id gamerTag } }
                      }
                      standing { stats { score { value } } }
                    }
                  }
                }
              }
            }";

        var all = new List<SetNode>();
        var page = 1;
        var totalPages = 1;

        while (page <= totalPages)
        {
            var data = await QueryAsync<PlayerData>(query, new { playerId, page, perPage = 25 });
            var sets = data.Player?.Sets;
            if (sets == null) break;

            totalPages = sets.PageInfo?.TotalPages ?? 1;
            if (sets.Nodes != null) all.AddRange(sets.Nodes);
            page++;
        }

        return all;
    }
}