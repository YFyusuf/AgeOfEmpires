using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public sealed class AiHttpResult { public string json,error; }
public static class AiGatewayClient
{
    // Fixed loopback destination; redirects/proxies disabled. No global Unity HTTP-policy relaxation.
    public static async Task<AiHttpResult> Analyze(string body,string token,CancellationToken cancellation)
    {
        try
        {
            using HttpClientHandler handler=new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false,UseCookies=false};
            using HttpClient client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(245)};
            using HttpRequestMessage request=new HttpRequestMessage(HttpMethod.Post,"http://127.0.0.1:8765/analyze");
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            request.Content=new StringContent(body,Encoding.UTF8,"application/json");
            using HttpResponseMessage response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancellation).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new AiHttpResult
                {
                    error = $"AI Gateway HTTP {(int)response.StatusCode} " +
                            $"({response.ReasonPhrase}). No action executed."
                };
            }
            using Stream stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using MemoryStream buffer=new();byte[] chunk=new byte[4096];int read;
            while((read=await stream.ReadAsync(chunk,0,chunk.Length,cancellation).ConfigureAwait(false))>0)
            {if(buffer.Length+read>100000)return new AiHttpResult{error="AI response exceeded limit."};buffer.Write(chunk,0,read);}
            return new AiHttpResult{json=Encoding.UTF8.GetString(buffer.ToArray())};
        }
        catch(OperationCanceledException){return new AiHttpResult{error="AI request cancelled or timed out. No action executed."};}
        catch(Exception){return new AiHttpResult{error="AI unavailable. Check Host gateway and Ollama. No action executed."};}
    }
}
