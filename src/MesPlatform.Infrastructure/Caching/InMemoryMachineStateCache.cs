using System.Collections.Concurrent;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Telemetry;
using Microsoft.Extensions.Caching.Memory;

namespace MesPlatform.Infrastructure.Caching;

public class InMemoryMachineStateCache : IMachineStateCache
{
    private const string CacheKeyPrefix = "machine:live:";
    private static readonly TimeSpan SlidingExpiration = TimeSpan.FromHours(2);

    private readonly IMemoryCache _memoryCache;
    private readonly ConcurrentDictionary<int, MachineLiveStateDto> _states = new();
    private int _isWarm;

    public InMemoryMachineStateCache(IMemoryCache memoryCache)
    {
        _memoryCache = memoryCache;
    }

    public bool IsWarm => Volatile.Read(ref _isWarm) == 1;

    public void MarkWarm()
    {
        Interlocked.Exchange(ref _isWarm, 1);
    }

    public void Set(MachineLiveStateDto state)
    {
        _states[state.MachineId] = state;
        _memoryCache.Set(
            GetCacheKey(state.MachineId),
            state,
            new MemoryCacheEntryOptions
            {
                SlidingExpiration = SlidingExpiration
            });
    }

    public MachineLiveStateDto? Get(int machineId)
    {
        if (_memoryCache.TryGetValue(GetCacheKey(machineId), out MachineLiveStateDto? cached) && cached is not null)
        {
            return cached;
        }

        return _states.TryGetValue(machineId, out var state) ? state : null;
    }

    public IReadOnlyList<MachineLiveStateDto> GetAll()
    {
        return _states.Values.ToList();
    }

    public void Remove(int machineId)
    {
        _states.TryRemove(machineId, out _);
        _memoryCache.Remove(GetCacheKey(machineId));
    }

    private static string GetCacheKey(int machineId) => $"{CacheKeyPrefix}{machineId}";
}
