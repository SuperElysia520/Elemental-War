using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;

public sealed partial class AccountClient
{
    public IEnumerator SocialRequest(Dictionary<string, object> args, Action<string, string> completed)
    {
        if (!IsAuthenticated)
        {
            completed(null, "请先登录账号。");
            yield break;
        }
        string token = AccessToken;
        yield return ClientRequest("POST", "/api/social", JsonConvert.SerializeObject(args), token, (body, status, error) =>
        {
            if (token != AccessToken) return;
            if (status == 401) ClearSession();
            completed(body, error);
        });
    }
}
