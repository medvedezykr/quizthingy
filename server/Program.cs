using System.Text.RegularExpressions;
using QuizAPI;
using StackExchange.Redis;
using System.Text.Json; 
using Microsoft.EntityFrameworkCore;



var builder = WebApplication.CreateBuilder(args);

if(builder.Configuration.GetValue<bool>("UseFakeRedis"))
{
  builder.Services.AddSingleton<ICacheService, FakeCache>();
}
else
{
    builder.Services.AddSingleton<ICacheService>(new RedisCache(builder.Configuration.GetConnectionString("DefaultRedis")!));
}

builder.Services.AddScoped<DBmng>(sp => new DBmng(builder.Configuration.GetConnectionString("DefaultNpg")!));


var app = builder.Build();



DBmng dbmng = new(builder.Configuration.GetConnectionString("DefaultNpg")); 
dbmng.InitializeDB();
//-----------------------------------------------------------------------------------------------------------------------
app.MapGet("/", (DBmng dbmng) =>
{
    return "works!";        
});
//-----------------------------------------------------------------------------------------------------------------------
app.MapPost("/postquiz", (DBmng dbmng,HttpRequest request, Preset preset) =>
{

    string? authHeader = request.Headers["Authorization"];
    if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer ")) 
    {
        return Results.Unauthorized();
    }

    string token = authHeader.Substring("Bearer ".Length);
    UserSession? serverSession = dbmng.GetIdAndExpTimeByToken(token);
    if (serverSession == null || serverSession.expiresAt < DateTime.UtcNow) 
    {
        return Results.Unauthorized();
    }

    if (dbmng.PresetNameExistsD(preset.name))
    {
        return Results.Conflict();
    }
   dbmng.AddFullPresetD(preset,serverSession.userid);

    return Results.Ok($"added {preset.name}!");
});

//-----------------------------------------------------------------------------------------------------------------------
app.MapGet("/getquiz/{quiz}", (DBmng dbmng,HttpContext context,int quiz) =>
{
 Preset quiztoget = dbmng.GetQuiz(quiz);
   return quiztoget;
});
//-----------------------------------------------------------------------------------------------------------------------
app.MapGet("/showquizes", async (ICacheService redis, DBmng dbmng) =>
{

        PresetView[] views = dbmng.GetAllQuizNames();
        
       return Results.Ok(views);
  
});
//-----------------------------------------------------------------------------------------------------------------------
app.MapPost("/register", (DBmng dbmng,User user) =>
{
    string usernamecheck = @"^[a-zA-Z0-9_-]{3,16}$";
    if(!Regex.IsMatch(user.name, usernamecheck))
    {
ErrorResponse Error = new();
    Error.error = "IncorrectUsernameFormat";
    Error.message = "Password has to have an uppercase, a lowercase, a num, have at least 4 uniques characters and be 6 chars long at mininmum";
return Results.BadRequest(Error);
    }
    if (dbmng.IsNameUsed(user.name.ToLower()))
    {
        ErrorResponse Error = new();
        Error.error = "UsernameAlreadyTaken";
        Error.message = "Choosen username is already taken";
return Results.Conflict(Error);
        }
    dbmng.AddUser(user.name, user.password);
return Results.Ok("registered successfully");
});
//-----------------------------------------------------------------------------------------------------------------------
 app.MapPost("/login", (DBmng dbmng,LoginRequest login) =>
    {
        if(!dbmng.IsNameUsed(login.username)){
            ErrorResponse err = new()
            {
                error = "InvalidCredentials",
                message = "Provided name or password are incorrect"
            };
            return Results.Conflict(err);
        }
         int? id = dbmng.GetIdByUser(login.username.ToLower());
       if(id==null||id==0)
        {
            ErrorResponse err = new()
            {
                error = "InvalidCredentials",
                message = "Provided name or password are incorrect"
            };
            return Results.Conflict(err);
        }
        if (!dbmng.CheckPassword(login.username.ToLower(), login.password))
        {
            ErrorResponse err = new()
            {
                error = "InvalidCredentials",
                message = "Provided name or password are incorrect"
            };
            return Results.Conflict(err);
      }
      
        return Results.Ok(dbmng.CreateSessionToken(Convert.ToInt32(id)));
       });
//-----------------------------------------------------------------------------------------------------------------------
app.MapPost("/logout", (DBmng dbmng,HttpRequest request) =>
{
string? authHeader = request.Headers["Authorization"];
if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer ")) 
    {
        return Results.Unauthorized();
    }

    string token = authHeader.Substring("Bearer ".Length);
    dbmng.DeleteSessionToken(token);
    return Results.Ok("logged out");

});
//-----------------------------------------------------------------------------------------------------------------------
app.MapDelete("/deletepreset/{quizid}", (DBmng dbmng,HttpRequest request,int quizid) =>
{
    string? authHeader = request.Headers["Authorization"];
if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer ")) 
    {
        return Results.Unauthorized();
    }

    string token = authHeader.Substring("Bearer ".Length);
    (int userid, DateTime expiresat) = dbmng.GetIdAndExpTimeByToken(token);
   int actualluserId= dbmng.GetAuthorId(quizid);
   if(userid!= actualluserId) return Results.Unauthorized();
   dbmng.DeletePreset(quizid); 

return Results.Ok();
});
//-----------------------------------------------------------------------------------------------------------------------
app.MapGet("/getuserspresets", (DBmng dbmng,HttpRequest request) =>
{
     string? authHeader = request.Headers["Authorization"];
if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer ")) 
    {
        return Results.Unauthorized();
    }

    string token = authHeader.Substring("Bearer ".Length);
(int userid, DateTime expiresat) = dbmng.GetIdAndExpTimeByToken(token);
PresetView  [] userspresets = dbmng.GetPresetViewsOfAUser(userid);
return Results.Ok(userspresets);
});
//-----------------------------------------------------------------------------------------------------------------------

app.Run();

public class ErrorResponse{
    public string error{get;set;}=string.Empty;
    public string message{get;set;}=string.Empty;
}
public class LoginRequest
{
    public  string username{get;set;}
    public  string password{get;set;}
}
public class PresetWithUserResponse
    {
        public string preset {get;set;}  = string.Empty;
        public string user {get;set;} = string.Empty;
        public bool IsSucess {get;set;}
        
    }