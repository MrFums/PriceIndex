using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#if SPT5
using SPTushonka.Common.Http;
#else
using SPT.Common.Http;
using SPT.Common.Utils;
#endif

namespace PriceIndex
{
    internal static class Wire
    {
        public static Task<string> PostToGame(string path, string json, int timeoutMs)
        {
            return Send(HttpMethod.Post, path, Packed(path, json), timeoutMs);
        }

        public static Task<string> PostToMod(string path, string json)
        {
#if SPT5
            return Send(HttpMethod.Post, path, Packed(path, json), 0);
#else
            return Send(HttpMethod.Post, path, new StringContent(json, Encoding.UTF8, "application/json"), 0);
#endif
        }

        public static Task<string> Get(string path)
        {
            return Send(HttpMethod.Get, path, null, 0);
        }

        private static HttpContent Packed(string path, string json)
        {
#if SPT5
            byte[] body = Zlib.Compress(Encoding.UTF8.GetBytes(json));
            if (Shuffle.RequestNeedsPacking(path))
                body = Shuffle.Pack(body);
#else
            byte[] body = Zlib.Compress(Encoding.UTF8.GetBytes(json), ZlibCompression.Maximum);
#endif
            return new ByteArrayContent(body);
        }

        private static async Task<string> Send(HttpMethod method, string path, HttpContent content, int timeoutMs)
        {
            Client client = RequestHandler.HttpClient;
            using (var timeout = timeoutMs > 0 ? new CancellationTokenSource(timeoutMs) : new CancellationTokenSource())
            using (HttpRequestMessage request = client.CreateNewHttpRequest(method, path))
            {
                if (content != null)
                    request.Content = content;

                using (HttpResponseMessage response = await client.HttpClient.SendAsync(request, timeout.Token).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        throw new Exception("the server answered " + (int)response.StatusCode);

                    byte[] data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
#if SPT5
                    if (data != null && data.Length > 0 && Shuffle.ResponseNeedsUnpacking(path))
                        data = Shuffle.Unpack(data);
#endif
                    if (data != null && Zlib.IsCompressed(data))
                        data = Zlib.Decompress(data);
                    return data == null ? string.Empty : Encoding.UTF8.GetString(data);
                }
            }
        }
    }
}
