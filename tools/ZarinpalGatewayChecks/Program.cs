using System.Net;
using System.Text;
using System.Text.Json;
using Northwind.Core.Services.Payments;

static void Check(bool ok,string what) { if(!ok) throw new Exception(what); Console.WriteLine("PASS " + what); }
static async Task Expect<T>(Func<Task> f, string what) where T:Exception { try { await f(); throw new Exception("Accepted " + what); } catch(T) { Console.WriteLine("PASS " + what); } }
var merchant=Guid.NewGuid().ToString(); // fictional; fake handler never opens a network connection
var callback=new Uri("https://shop.example.test/api/v1/payment/zarinpal/callback");
var replies=new Queue<(HttpStatusCode,string)>();
var requests=new List<(Uri Uri,string Body)>();
using var gateway=ZarinpalGateway.CreateForTests(new FakeHandler(async request=> {
    requests.Add((request.RequestUri!,await request.Content!.ReadAsStringAsync()));
    var (status,json)=replies.Dequeue();
    return new HttpResponseMessage(status){Content=new StringContent(json,Encoding.UTF8,"application/json")};
}),merchant,callback);
const string authority="S0000000000000000000000000000wwOGYpd";
replies.Enqueue((HttpStatusCode.OK,"{\"data\":{\"code\":100,\"authority\":\""+authority+"\"},\"errors\":[]}"));
var payment=await gateway.RequestAsync(1234.5m);
Check(payment.Authority==authority && payment.RedirectUri.ToString()=="https://sandbox.zarinpal.com/pg/StartPay/"+authority,"valid request and fixed sandbox redirect");
using (var json=JsonDocument.Parse(requests[0].Body)) {
 var root=json.RootElement;
 Check(requests[0].Uri.ToString()=="https://sandbox.zarinpal.com/pg/v4/payment/request.json" && root.GetProperty("amount").GetInt64()==12345 && root.GetProperty("currency").GetString()=="IRR" && root.GetProperty("callback_url").GetString()==callback.AbsoluteUri,"toman converted exactly to rial, trusted callback");
 Check(!root.TryGetProperty("cardNumber",out _) && !root.TryGetProperty("mobile",out _),"no card data or unnecessary customer data");
}
replies.Enqueue((HttpStatusCode.OK,"{\"data\":{\"code\":100,\"ref_id\":201}}"));
var verified=await gateway.VerifyAsync(authority,1234.5m);
Check(!verified.PreviouslyVerified && verified.ReferenceId==201,"verify success");
using(var json=JsonDocument.Parse(requests[1].Body)) Check(json.RootElement.GetProperty("authority").GetString()==authority && json.RootElement.GetProperty("amount").GetInt64()==12345,"verify uses stored authority and amount");
replies.Enqueue((HttpStatusCode.OK,"{\"data\":{\"code\":101,\"ref_id\":201}}"));
Check((await gateway.VerifyAsync(authority,1234.5m)).PreviouslyVerified,"provider code 101 is already verified");
replies.Enqueue((HttpStatusCode.OK,"{\"data\":{\"code\":-21}}"));
await Expect<ZarinpalRejectedException>(()=>gateway.VerifyAsync(authority,1234.5m),"explicit provider rejection is not success");
replies.Enqueue((HttpStatusCode.OK,"{\"data\":{\"code\":100}}"));
await Expect<ZarinpalUnknownOutcomeException>(()=>gateway.VerifyAsync(authority,1234.5m),"missing reference requires reconciliation");
replies.Enqueue((HttpStatusCode.OK,"{\"data\":{\"code\":\"100\"}}"));
await Expect<ZarinpalUnknownOutcomeException>(()=>gateway.VerifyAsync(authority,1234.5m),"malformed code requires reconciliation");
replies.Enqueue((HttpStatusCode.OK,"{\"data\":{\"code\":100,\"authority\":\"../../example\"}}"));
await Expect<ZarinpalUnknownOutcomeException>(()=>gateway.RequestAsync(1234.5m),"unsafe authority rejected");
replies.Enqueue((HttpStatusCode.InternalServerError,"{}"));
await Expect<ZarinpalUnknownOutcomeException>(()=>gateway.RequestAsync(1234.5m),"server error is uncertain not success");
await Expect<ArgumentOutOfRangeException>(()=>gateway.RequestAsync(999m),"below gateway minimum rejected");
await Expect<ArgumentOutOfRangeException>(()=>gateway.RequestAsync(1234.51m),"fractional rial rejected without rounding");
await Expect<ArgumentException>(()=>gateway.VerifyAsync("../bad",1234.5m),"unsafe stored authority rejected");
await Expect<ArgumentException>(()=>Task.Run(()=>ZarinpalGateway.CreateForTests(new FakeHandler(_=>Task.FromResult(new HttpResponseMessage())),merchant,new Uri("http://shop.example.test/callback"))),"non-HTTPS callback rejected");
Console.WriteLine("Fake HTTP only; no actual gateway, callback, order transaction or real payment was tested.");
sealed class FakeHandler(Func<HttpRequestMessage,Task<HttpResponseMessage>> handle) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken) => handle(request);
}
