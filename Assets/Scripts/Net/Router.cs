using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace HomeRange.Net
{
    /// <summary>Asks the home router (UPnP) to pass one port on to this PC while a game is hosted, and what the house's address on the internet is. Off unless the player leaves the switch on.</summary>
    public class Router
    {
        string control, service, local; int port; bool open; static readonly HttpClient http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 512 * 1024 };
        /// <summary>The address friends can use, or null.</summary>
        public string Outside { get; private set; }
        /// <summary>The internet provider shares one address between houses, so nobody can connect from outside.</summary>
        public bool Shared { get; private set; }
        public bool Opened => open;

        static XDocument Xml(string t) { using (var r = XmlReader.Create(new StringReader(t), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) return XDocument.Load(r); }
        static async Task<List<string>> Places()
        {
            var found = new List<string>(); const string Kind = "urn:schemas-upnp-org:device:InternetGatewayDevice:1"; var ask = Encoding.ASCII.GetBytes($"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: {Kind}\r\n\r\n"); var to = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            var mine = Dns.GetHostEntry(Dns.GetHostName()).AddressList.Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList(); await Task.WhenAll(mine.Select(async a =>
            {
                try { using (var u = new UdpClient(new IPEndPoint(a, 0))) { for (int i = 0; i < 2; i++) await u.SendAsync(ask, ask.Length, to).ConfigureAwait(false); var end = Task.Delay(3000); while (true) { var r = u.ReceiveAsync(); if (await Task.WhenAny(r, end).ConfigureAwait(false) == end) { _ = r.ContinueWith(x => x.Exception); return; } var got = r.Result; string t = Encoding.ASCII.GetString(got.Buffer); foreach (var line in t.Split('\n')) if (line.StartsWith("location:", StringComparison.OrdinalIgnoreCase)) { string where = line.Substring(9).Trim(); if (Uri.TryCreate(where, UriKind.Absolute, out var x) && x.Scheme == "http" && IPAddress.TryParse(x.Host, out var h) && h.Equals(got.RemoteEndPoint.Address)) lock (found) if (!found.Contains(where)) found.Add(where); } } } } catch (Exception) { }
            })).ConfigureAwait(false); return found;
        }
        async Task<XDocument> Call(string what, params (string k, string v)[] args)
        {
            string body = $"<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:{what} xmlns:u=\"{service}\">{string.Concat(args.Select(a => $"<{a.k}>{a.v}</{a.k}>"))}</u:{what}></s:Body></s:Envelope>";
            using (var m = new HttpRequestMessage(HttpMethod.Post, control) { Content = new StringContent(body, Encoding.UTF8, "text/xml") }) { m.Headers.TryAddWithoutValidation("SOAPAction", $"\"{service}#{what}\""); using (var r = await http.SendAsync(m).ConfigureAwait(false)) { string t = await r.Content.ReadAsStringAsync().ConfigureAwait(false); if (r.IsSuccessStatusCode) return Xml(t); string code = null; try { code = Value(Xml(t), "errorCode"); } catch (XmlException) { } throw new IOException(code ?? ((int)r.StatusCode).ToString()); } }
        }
        static string Value(XDocument x, string name) => x.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();
        /// <summary>place is only for tests: the router's description. Returns what went wrong, or null.</summary>
        public async Task<string> Open(int port, string place = null)
        {
            this.port = port; foreach (var at in place != null ? new List<string> { place } : await Places().ConfigureAwait(false))
                try
                {
                    var x = Xml(await http.GetStringAsync(at).ConfigureAwait(false)); var s = x.Descendants().Where(e => e.Name.LocalName == "service").FirstOrDefault(e => { string k = e.Elements().FirstOrDefault(c => c.Name.LocalName == "serviceType")?.Value.Trim() ?? ""; return k.StartsWith("urn:schemas-upnp-org:service:WANIPConnection:") || k.StartsWith("urn:schemas-upnp-org:service:WANPPPConnection:"); }); if (s == null) continue;
                    service = s.Elements().First(c => c.Name.LocalName == "serviceType").Value.Trim(); var to = new Uri(new Uri(at), s.Elements().First(c => c.Name.LocalName == "controlURL").Value.Trim()); if (to.Host != new Uri(at).Host || service.IndexOfAny(new[] { '<', '"', '&' }) >= 0) continue; control = to.ToString();
                    using (var u = new UdpClient(AddressFamily.InterNetwork)) { u.Connect(to.Host, to.Port); local = ((IPEndPoint)u.Client.LocalEndPoint).Address.ToString(); }
                    try { string o = Value(await Call("GetExternalIPAddress").ConfigureAwait(false), "NewExternalIPAddress"); if (IPAddress.TryParse(o, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && !ip.Equals(IPAddress.Any)) { var b = ip.GetAddressBytes(); Shared = place == null && Wire.Near(ip) || b[0] == 100 && b[1] >= 64 && b[1] < 128; Outside = o; } } catch (IOException) { }
                    return await Renew().ConfigureAwait(false);
                }
                catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is XmlException || e is IOException || e is SocketException || e is UriFormatException || e is InvalidOperationException) { }
            return "Your router didn't answer. It may have UPnP turned off.";
        }
        /// <summary>For four hours at a time where the router knows that, so nothing stays open after a crash.</summary>
        public async Task<string> Renew()
        {
            if (control == null) return null; string bad = null; foreach (var time in new[] { "14400", "0" })
                try { await Call("AddPortMapping", ("NewRemoteHost", ""), ("NewExternalPort", port.ToString()), ("NewProtocol", "TCP"), ("NewInternalPort", port.ToString()), ("NewInternalClient", local), ("NewEnabled", "1"), ("NewPortMappingDescription", "Home Range golf"), ("NewLeaseDuration", time)).ConfigureAwait(false); open = true; return null; }
                catch (IOException e) { bad = e.Message == "718" ? $"Port {port} already goes to another PC in your router. Pick another port." : $"Your router said no (error {e.Message})."; if (e.Message == "718") break; }
                catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is XmlException) { bad = "Your router didn't answer."; break; }
            return bad;
        }
        public async Task Close() { if (!open) return; open = false; try { await Call("DeletePortMapping", ("NewRemoteHost", ""), ("NewExternalPort", port.ToString()), ("NewProtocol", "TCP")).ConfigureAwait(false); } catch (Exception) { } }
    }
}
