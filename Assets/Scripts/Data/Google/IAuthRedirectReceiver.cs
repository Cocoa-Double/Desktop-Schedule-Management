using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 구글 로그인 뒤 브라우저가 돌려보내는 인증 코드를 받는 곳. 데스크톱은 127.0.0.1 루프백(LoopbackAuthReceiver), 모바일은 앱 딥링크입니다.
    /// </summary>
    /// <remarks>한 번 쓰고 버립니다(Dispose). RedirectUri 는 인증 요청과 토큰 교환에 같은 값으로 넣습니다.</remarks>
    public interface IAuthRedirectReceiver : IDisposable
    {
        /// <summary>인증 요청의 redirect_uri.</summary>
        string RedirectUri { get; }

        /// <summary>
        /// 이 로그인 요청의 state. 넣으면 state 가 다른 응답(다른 프로그램·앱이 보낸 가짜 응답)은 버리고 계속 기다립니다. 인증 주소를 열기 전에 부릅니다.
        /// </summary>
        void ExpectState(string state);

        /// <summary>code 나 error 가 담긴 응답이 올 때까지 기다립니다. 취소되면 OperationCanceledException.</summary>
        UniTask<LoopbackAuthReceiver.Callback> WaitAsync(CancellationToken cancellationToken);
    }
}
