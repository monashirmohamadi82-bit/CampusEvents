using System.IO;
using System.Net;
using System.Text.Encodings.Web;
using CampusEvents.Application.Authentication;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace CampusEvents.Infrastructure.Email;

public sealed class GmailEmailSender(
    IOptions<GmailSmtpOptions> smtpOptions,
    IOptions<FrontendOptions> frontendOptions) : IEmailSender
{
    private const string SmtpHost = "smtp.gmail.com";
    private const int SmtpPort = 587;

    public async Task SendEmailConfirmationAsync(
        EmailConfirmationMessage confirmation,
        CancellationToken cancellationToken)
    {
        var confirmationUrl = BuildConfirmationUrl(
            frontendOptions.Value.BaseUrl,
            confirmation,
            confirmation.NewEmail);

        var safeFirstName = HtmlEncoder.Default.Encode(confirmation.FirstName);
        var isEmailChange = confirmation.NewEmail is not null;
        var safeNewEmail = isEmailChange
            ? HtmlEncoder.Default.Encode(confirmation.NewEmail!)
            : null;
        var safeConfirmationUrl = HtmlEncoder.Default.Encode(confirmationUrl);
        var email = new MimeMessage();
        email.Subject = isEmailChange
            ? "تأیید نشانی ایمیل جدید شما در سامانه Campus Events"
            : "تأیید حساب کاربری شما در سامانه Campus Events";
        email.Body = new BodyBuilder
        {
            TextBody = isEmailChange
                ? $"سلام {confirmation.FirstName} عزیز،\n\n" +
                  $"برای تأیید نشانی ایمیل جدید {confirmation.NewEmail}، لطفاً پیوند زیر را باز کنید:\n" +
                  $"{confirmationUrl}\n\n" +
                  "تا پیش از تأیید این پیوند، نشانی ایمیل قبلی شما فعال می‌ماند.\n\n" +
                  "اگر شما درخواست تغییر ایمیل نداده‌اید، این پیام را نادیده بگیرید.\n\n" +
                  "با احترام،\nتیم Campus Events"
                :
                $"سلام {confirmation.FirstName} عزیز،\n\n" +
                "به سامانه Campus Events خوش آمدید!\n\n" +
                "از ثبت‌نام شما سپاسگزاریم.\n\n" +
                "برای فعال‌سازی حساب کاربری خود، لطفاً روی لینک زیر کلیک کنید:\n" +
                $"{confirmationUrl}\n\n" +
                "پس از کلیک روی این لینک، نشانی ایمیل شما تأیید و حساب کاربری‌تان فعال می‌شود. " +
                "سپس می‌توانید وارد سامانه شوید و رویدادهای دانشگاهی را مشاهده کرده و " +
                "در رویدادهای موردعلاقهٔ خود ثبت‌نام کنید.\n\n" +
                "اگر شما در این سامانه ثبت‌نام نکرده‌اید، این ایمیل را نادیده بگیرید.\n\n" +
                "با احترام،\nتیم Campus Events",
            HtmlBody = BuildHtmlEmail(
                isEmailChange
                    ? $"<h2>تأیید نشانی ایمیل جدید</h2>" +
                      $"<p>سلام {safeFirstName} عزیز،</p>" +
                      $"<p>برای تأیید نشانی ایمیل جدید <bdi>{safeNewEmail}</bdi>، روی دکمهٔ زیر کلیک کنید:</p>" +
                      "<p class=\"button-wrap\">" +
                      $"<a class=\"button\" href=\"{safeConfirmationUrl}\">تأیید ایمیل جدید</a>" +
                      "</p>" +
                      "<p>تا پیش از تأیید این پیوند، نشانی ایمیل قبلی شما فعال می‌ماند.</p>" +
                      "<p>اگر شما درخواست تغییر ایمیل نداده‌اید، این پیام را نادیده بگیرید.</p>" +
                      "<p>با احترام،<br>تیم Campus Events</p>"
                    : $"<h2>تأیید حساب کاربری</h2>" +
                      $"<p>سلام {safeFirstName} عزیز،</p>" +
                      "<p>به سامانه Campus Events خوش آمدید!</p>" +
                      "<p>از ثبت‌نام شما سپاسگزاریم.</p>" +
                      "<p>برای فعال‌سازی حساب کاربری خود، لطفاً روی دکمهٔ زیر کلیک کنید:</p>" +
                      "<p class=\"button-wrap\">" +
                      $"<a class=\"button\" href=\"{safeConfirmationUrl}\">تأیید حساب کاربری</a>" +
                      "</p>" +
                      "<p>پس از کلیک روی این دکمه، نشانی ایمیل شما تأیید و حساب کاربری‌تان فعال می‌شود. " +
                      "سپس می‌توانید وارد سامانه شوید و رویدادهای دانشگاهی را مشاهده کرده و " +
                      "در رویدادهای موردعلاقهٔ خود ثبت‌نام کنید.</p>" +
                      "<p>اگر شما در این سامانه ثبت‌نام نکرده‌اید، این ایمیل را نادیده بگیرید.</p>" +
                      "<p>با احترام،<br>تیم Campus Events</p>")
        }.ToMessageBody();

        await SendEmailAsync(email, confirmation.Email, cancellationToken);
    }

    public async Task SendAccountReactivationAsync(
        AccountReactivationMessage message,
        CancellationToken cancellationToken)
    {
        var link = BuildAccountReactivationUrl(
            frontendOptions.Value.BaseUrl,
            message);
        var safeFirstName = HtmlEncoder.Default.Encode(message.FirstName);
        var safeLink = HtmlEncoder.Default.Encode(link);
        var email = new MimeMessage
        {
            Subject = "فعال‌سازی دوبارهٔ حساب Campus Events",
            Body = new BodyBuilder
            {
                TextBody =
                    $"سلام {message.FirstName} عزیز،\n\n" +
                    "برای فعال‌سازی دوبارهٔ حساب خود، پیوند زیر را باز کنید:\n" +
                    $"{link}\n\n" +
                    "اگر شما این درخواست را نداده‌اید، این پیام را نادیده بگیرید.\n\n" +
                    "با احترام،\nتیم Campus Events",
                HtmlBody = BuildHtmlEmail(
                    "<h2>فعال‌سازی دوبارهٔ حساب</h2>" +
                    $"<p>سلام {safeFirstName} عزیز،</p>" +
                    "<p>برای فعال‌سازی دوبارهٔ حساب خود، روی دکمهٔ زیر کلیک کنید:</p>" +
                    "<p class=\"button-wrap\">" +
                    $"<a class=\"button\" href=\"{safeLink}\">فعال‌سازی دوبارهٔ حساب</a>" +
                    "</p>" +
                    "<p>اگر شما این درخواست را نداده‌اید، این پیام را نادیده بگیرید.</p>" +
                    "<p>با احترام،<br>تیم Campus Events</p>")
            }.ToMessageBody()
        };

        await SendEmailAsync(email, message.Email, cancellationToken);
    }

    public async Task SendPasswordResetCodeAsync(
        PasswordResetCodeMessage message,
        CancellationToken cancellationToken)
    {
        var safeCode = HtmlEncoder.Default.Encode(message.Code);
        var email = new MimeMessage
        {
            Subject = "بازیابی گذرواژهٔ Campus Events",
            Body = new BodyBuilder
            {
                TextBody =
                    $"کد بازیابی گذرواژهٔ شما: {message.Code}\n\n" +
                    "این کد تا ۵ دقیقه اعتبار دارد.",
                HtmlBody = BuildHtmlEmail(
                    "<h2>بازیابی گذرواژه</h2>" +
                    "<p>درخواست بازیابی گذرواژه برای حساب شما ثبت شده است.</p>" +
                    $"<p class=\"code\">{safeCode}</p>" +
                    "<p>این کد تا ۵ دقیقه اعتبار دارد. اگر شما درخواست بازیابی نداده‌اید، " +
                    "این ایمیل را نادیده بگیرید.</p>")
            }.ToMessageBody()
        };

        await SendEmailAsync(email, message.Email, cancellationToken);
    }

    public async Task SendWelcomeEmailAsync(
        WelcomeEmailMessage message,
        CancellationToken cancellationToken)
    {
        var fullName = $"{message.FirstName} {message.LastName}";
        var safeFullName = HtmlEncoder.Default.Encode(fullName);
        var email = new MimeMessage
        {
            Subject = "به سامانه Campus Events خوش آمدید!",
            Body = new BodyBuilder
            {
                TextBody =
                    $"سلام {fullName} عزیز،\n\n" +
                    "حساب کاربری شما با موفقیت تأیید شد. خوشحالیم که به سامانه Campus Events پیوسته‌اید.\n\n" +
                    "از این پس می‌توانید در سامانه:\n" +
                    "- رویدادهای دانشگاهی را مشاهده کنید.\n" +
                    "- رویدادها را بر اساس عنوان و دسته‌بندی جست‌وجو کنید.\n" +
                    "- در رویدادهای موردعلاقهٔ خود ثبت‌نام کنید.\n" +
                    "- وضعیت ثبت‌نام‌های خود را مشاهده کنید.\n\n" +
                    "برای شروع، وارد حساب کاربری خود شوید و رویدادهای موجود را بررسی کنید.\n\n" +
                    "از همراهی شما سپاسگزاریم.\n\n" +
                    "با آرزوی تجربه‌ای خوب،\nتیم Campus Events",
                HtmlBody = BuildHtmlEmail(
                    $"<h2>خوش آمدید!</h2>" +
                    $"<p>سلام {safeFullName} عزیز،</p>" +
                    "<p>حساب کاربری شما با موفقیت تأیید شد. خوشحالیم که به سامانه Campus Events پیوسته‌اید.</p>" +
                    "<p>از این پس می‌توانید در سامانه:</p>" +
                    "<ul>" +
                    "<li>رویدادهای دانشگاهی را مشاهده کنید.</li>" +
                    "<li>رویدادها را بر اساس عنوان و دسته‌بندی جست‌وجو کنید.</li>" +
                    "<li>در رویدادهای موردعلاقهٔ خود ثبت‌نام کنید.</li>" +
                    "<li>وضعیت ثبت‌نام‌های خود را مشاهده کنید.</li>" +
                    "</ul>" +
                    "<p>برای شروع، وارد حساب کاربری خود شوید و رویدادهای موجود را بررسی کنید.</p>" +
                    "<p>از همراهی شما سپاسگزاریم.</p>" +
                    "<p>با آرزوی تجربه‌ای خوب،<br>تیم Campus Events</p>")
            }.ToMessageBody()
        };

        await SendEmailAsync(email, message.Email, cancellationToken);
    }

    private static string BuildHtmlEmail(string content) =>
        $$"""
          <!doctype html>
          <html lang="fa" dir="rtl">
          <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>Campus Events</title>
              <style>
                  body {
                      margin: 0;
                      padding: 0;
                      background-color: #f3f6fa;
                      color: #233247;
                      font-family: Vazirmatn, Tahoma, Arial, sans-serif;
                      line-height: 1.9;
                  }
                  .page {
                      width: 100%;
                      background-color: #f3f6fa;
                  }
                  .container {
                      width: 100%;
                      max-width: 620px;
                  }
                  .header {
                      padding: 28px 24px;
                      background-color: #173b63;
                      color: #ffffff;
                      text-align: center;
                      border-radius: 12px 12px 0 0;
                  }
                  .header h1 {
                      margin: 0;
                      font-size: 24px;
                      line-height: 1.5;
                  }
                  .header p {
                      margin: 6px 0 0;
                      color: #dce8f5;
                      font-size: 14px;
                  }
                  .content {
                      padding: 32px;
                      background-color: #ffffff;
                      font-size: 16px;
                  }
                  .content h2 {
                      margin: 0 0 18px;
                      color: #173b63;
                      font-size: 21px;
                  }
                  .content p {
                      margin: 0 0 16px;
                  }
                  .content ul {
                      margin: 0 0 20px;
                      padding-right: 24px;
                  }
                  .content li {
                      margin-bottom: 8px;
                  }
                  .button-wrap {
                      margin: 24px 0 !important;
                      text-align: center;
                  }
                  .button {
                      display: inline-block;
                      padding: 12px 28px;
                      border-radius: 8px;
                      background-color: #176b58;
                      color: #ffffff !important;
                      font-weight: bold;
                      text-decoration: none;
                  }
                  .code {
                      margin: 20px 0 !important;
                      padding: 12px;
                      border: 1px dashed #9cb3cc;
                      border-radius: 8px;
                      background-color: #f3f6fa;
                      color: #173b63;
                      direction: ltr;
                      font-size: 24px;
                      font-weight: bold;
                      letter-spacing: 4px;
                      text-align: center;
                  }
                  .footer {
                      padding: 18px 24px;
                      border-radius: 0 0 12px 12px;
                      background-color: #e8eef5;
                      color: #5b6b7e;
                      font-size: 13px;
                      text-align: center;
                  }
                  @media only screen and (max-width: 600px) {
                      .container {
                          width: 100% !important;
                      }
                      .header {
                          padding: 22px 18px !important;
                      }
                      .content {
                          padding: 24px 18px !important;
                          font-size: 15px !important;
                      }
                  }
              </style>
          </head>
          <body lang="fa" dir="rtl" style="margin:0;padding:0;background-color:#f3f6fa;color:#233247;font-family:Vazirmatn,Tahoma,Arial,sans-serif;line-height:1.9;">
              <table class="page" role="presentation" lang="fa" dir="rtl" width="100%" cellpadding="0" cellspacing="0" style="width:100%;background-color:#f3f6fa;font-family:Vazirmatn,Tahoma,Arial,sans-serif;">
                  <tr>
                      <td align="center" style="padding:24px 12px;">
                          <table class="container" role="presentation" width="100%" cellpadding="0" cellspacing="0" style="width:100%;max-width:620px;border-collapse:separate;border-spacing:0;">
                              <tr>
                                  <td class="header" style="padding:28px 24px;background-color:#173b63;color:#ffffff;text-align:center;border-radius:12px 12px 0 0;font-family:Vazirmatn,Tahoma,Arial,sans-serif;">
                                      <h1 style="margin:0;font-size:24px;line-height:1.5;">Campus Events</h1>
                                      <p style="margin:6px 0 0;color:#dce8f5;font-size:14px;">سامانه رویدادهای دانشگاهی</p>
                                  </td>
                              </tr>
                              <tr>
                                  <td class="content" lang="fa" dir="rtl" style="padding:32px;background-color:#ffffff;color:#233247;font-family:Vazirmatn,Tahoma,Arial,sans-serif;font-size:16px;line-height:1.9;text-align:right;">
                                      {{content}}
                                  </td>
                              </tr>
                              <tr>
                                  <td class="footer" style="padding:18px 24px;border-radius:0 0 12px 12px;background-color:#e8eef5;color:#5b6b7e;font-family:Vazirmatn,Tahoma,Arial,sans-serif;font-size:13px;line-height:1.8;text-align:center;">
                                      این پیام به‌صورت خودکار از سامانه Campus Events ارسال شده است.
                                  </td>
                              </tr>
                          </table>
                      </td>
                  </tr>
              </table>
          </body>
          </html>
          """;

    private async Task SendEmailAsync(
        MimeMessage email,
        string recipient,
        CancellationToken cancellationToken)
    {
        var smtp = smtpOptions.Value;
        if (string.IsNullOrWhiteSpace(smtp.SenderAddress) ||
            string.IsNullOrWhiteSpace(smtp.AppPassword) ||
            !MailboxAddress.TryParse(smtp.SenderAddress, out var senderAddress) ||
            senderAddress is null ||
            !MailboxAddress.TryParse(recipient, out var recipientAddress) ||
            recipientAddress is null)
        {
            throw new EmailDeliveryException();
        }

        email.From.Add(senderAddress);
        email.To.Add(recipientAddress);

        using var client = new SmtpClient();
        try
        {
            await client.ConnectAsync(
                SmtpHost,
                SmtpPort,
                SecureSocketOptions.StartTls,
                cancellationToken);
            await client.AuthenticateAsync(
                smtp.SenderAddress,
                smtp.AppPassword,
                cancellationToken);
            await client.SendAsync(
                FormatOptions.Default,
                new SmtpSendRequest(email),
                cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is SmtpCommandException or
                SmtpProtocolException or
                IOException or
                System.Security.Authentication.AuthenticationException or
                MailKit.Security.AuthenticationException or
                WebException)
        {
            throw new EmailDeliveryException();
        }
    }

    private static string BuildConfirmationUrl(
        string? frontendBaseUrl,
        EmailConfirmationMessage confirmation,
        string? newEmail)
    {
        if (string.IsNullOrWhiteSpace(frontendBaseUrl) ||
            !Uri.TryCreate(
                frontendBaseUrl.TrimEnd('/') + "/",
                UriKind.Absolute,
                out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttp &&
             frontendUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new EmailDeliveryException();
        }

        var confirmationUri = new Uri(frontendUri, "confirm-email");
        var uriBuilder = new UriBuilder(confirmationUri)
        {
            Query =
                $"userId={Uri.EscapeDataString(confirmation.UserId)}" +
                $"&token={Uri.EscapeDataString(confirmation.ConfirmationToken)}" +
                (newEmail is null
                    ? string.Empty
                    : $"&newEmail={Uri.EscapeDataString(newEmail)}")
        };

        return uriBuilder.Uri.AbsoluteUri;
    }

    private static string BuildAccountReactivationUrl(
        string? frontendBaseUrl,
        AccountReactivationMessage message)
    {
        if (string.IsNullOrWhiteSpace(frontendBaseUrl) ||
            !Uri.TryCreate(
                frontendBaseUrl.TrimEnd('/') + "/",
                UriKind.Absolute,
                out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttp &&
             frontendUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new EmailDeliveryException();
        }

        var uriBuilder = new UriBuilder(new Uri(frontendUri, "reactivate-account"))
        {
            Query =
                $"userId={Uri.EscapeDataString(message.UserId)}" +
                $"&token={Uri.EscapeDataString(message.Token)}"
        };
        return uriBuilder.Uri.AbsoluteUri;
    }
}
