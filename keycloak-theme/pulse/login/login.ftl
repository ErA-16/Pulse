<!DOCTYPE html>
<html lang="${lang}" class="login-pulse">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>Sign in to Pulse</title>
  <#list properties.styles?split(' ') as style>
  <link href="${url.resourcesPath}/${style}" rel="stylesheet" />
  </#list>
</head>
<body class="pulse-body">
  <div class="pulse-auth">
    <aside class="pulse-brand">
      <div class="pulse-brand__top">
        <div class="pulse-brand__mark">
          <img src="${url.resourcesPath}/img/pulse-mark.svg" alt="" />
          <span>Pulse</span>
        </div>
        <p class="pulse-eyebrow">Hospital sign in</p>
      </div>

      <div class="pulse-brand__body">
        <h1>Back to the dispatch desk.</h1>
        <p>Use your hospital account to dispatch and track samples.</p>
        <svg viewBox="0 0 420 150" fill="none" aria-hidden="true">
          <path d="M5 125C90 130 100 45 185 60S285 130 360 55" stroke="#e4572e" stroke-width="3" stroke-linecap="round" stroke-dasharray="7 11" />
          <circle cx="185" cy="60" r="7" fill="#e9a23b" />
          <circle cx="360" cy="55" r="7" fill="#fffcf7" />
        </svg>
        <div class="pulse-brand__points">
          <div><span class="pulse-dot pulse-dot--orange"></span> Continue to the secure sign-in page</div>
          <div><span class="pulse-dot pulse-dot--amber"></span> Return to your dispatch dashboard</div>
        </div>
      </div>

      <p class="pulse-brand__foot">Built for hospitals, laboratories, and blood banks moving time-critical samples across Lagos.</p>
    </aside>

    <main class="pulse-panel">
      <div class="pulse-card">
        <div class="pulse-card__head">
          <p class="pulse-eyebrow">Welcome back</p>
          <span class="pulse-badge">Secure access</span>
        </div>
        <h2>Sign in to Pulse</h2>
        <p class="pulse-card__intro">Enter your hospital account details to continue.</p>

        <#if message?has_content && (message.type != 'warning' || !isAppInitiatedAction??)>
          <div class="pulse-alert" role="alert">${kcSanitize(message.summary)?no_esc}</div>
        </#if>
        <#if messagesPerField.existsError('username','password')>
          <div class="pulse-alert" role="alert">${kcSanitize(messagesPerField.getFirstError('username','password'))?no_esc}</div>
        </#if>

        <form id="kc-form-login" class="pulse-form" action="${url.loginAction}" method="post" novalidate="novalidate" onsubmit="document.getElementById('kc-login').disabled = true; return true;">
          <#if !usernameHidden??>
            <div class="pulse-field">
              <label for="username">Email or username</label>
              <input id="username" name="username" type="text" autocomplete="username" autofocus value="${login.username!''}" />
            </div>
          <#else>
            <div class="pulse-alert">${auth.attemptedUsername!''}</div>
          </#if>

          <div class="pulse-field">
            <label for="password">Password</label>
            <input id="password" name="password" type="password" autocomplete="current-password" <#if usernameHidden??>autofocus</#if> />
            <#if realm.resetPasswordAllowed>
              <a class="pulse-link" href="${url.loginResetCredentialsUrl}">Forgot password?</a>
            </#if>
          </div>

          <#if realm.rememberMe && !usernameHidden??>
            <label class="pulse-check">
              <input type="checkbox" id="rememberMe" name="rememberMe" <#if login.rememberMe??>checked</#if> />
              <span>Keep me signed in</span>
            </label>
          </#if>

          <input type="hidden" id="id-hidden-input" name="credentialId" <#if auth.selectedCredential?has_content>value="${auth.selectedCredential}"</#if> />
          <button class="pulse-submit" id="kc-login" name="login" type="submit">Sign in</button>
        </form>

        <div class="pulse-card__foot">
          <p class="pulse-eyebrow">Pulse dispatch</p>
          <p>One clear record from pickup to receiving decision.</p>
        </div>
      </div>
    </main>
  </div>
</body>
</html>
