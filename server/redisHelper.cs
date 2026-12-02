using StackExchange.Redis;
namespace QuizAPI
{
    public interface ICacheService
    {
        


    } 
public class RedisCache : ICacheService
    {
        
          public RedisCache(string connectionString)
    {
        var redis = ConnectionMultiplexer.Connect(connectionString);
       var db = redis.GetDatabase();
    }



    }

public class FakeCache : ICacheService
    {
        
    }

}