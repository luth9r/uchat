namespace uchat.Contracts;

public static class ApiRoutes
{
    public static class Auth
    {
        public const string Register = "/api/auth/register";
        public const string Login = "/api/auth/login";
        public const string Logout = "/api/auth/logout";
    }

    public static class Users
    {
        public const string ChangePassword = "/api/me/password";
    }

    public static class Invites
    {
        public const string Create = "/api/invites";
        public const string Accept = "/api/invites/accept";
        public const string Quota = "/api/invites/quota";
    }

    public static class Chats
    {
        public const string List = "/api/chats";
        public const string MessagesPattern = "/api/chats/{chatId:guid}/messages";
        public const string AttachmentsPattern = "/api/chats/{chatId:guid}/attachments";
        public const string KeyExchangePattern = "/api/chats/{chatId:guid}/key-exchange";

        public static string Messages(Guid chatId) => $"/api/chats/{chatId}/messages";
        public static string Attachments(Guid chatId) => $"/api/chats/{chatId}/attachments";
        public static string KeyExchange(Guid chatId) => $"/api/chats/{chatId}/key-exchange";

        public static string Messages(Guid chatId, Guid? beforeId, int limit) =>
            beforeId.HasValue
                ? $"/api/chats/{chatId}/messages?beforeId={beforeId.Value}&limit={limit}"
                : $"/api/chats/{chatId}/messages?limit={limit}";
    }

    public static class Messages
    {
        public const string ByIdPattern = "/api/messages/{messageId:guid}";
        public const string ReactionsPattern = "/api/messages/{messageId:guid}/reactions";

        public static string ById(Guid messageId) => $"/api/messages/{messageId}";
        public static string Reactions(Guid messageId) => $"/api/messages/{messageId}/reactions";
    }

    public static class Attachments
    {
        public const string ByIdPattern = "/api/attachments/{attachmentId:guid}";

        public static string ById(Guid attachmentId) => $"/api/attachments/{attachmentId}";
    }

    public static class Events
    {
        public const string Stream = "/api/events";
    }
}
