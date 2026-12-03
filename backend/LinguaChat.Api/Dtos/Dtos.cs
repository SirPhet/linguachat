using LinguaChat.Data.Entities;

namespace LinguaChat.Api.Dtos;

// ---------- Users / Auth ----------
public record UserDto(int Id, string Username, string DisplayName, string PreferredLanguage, string? AvatarUrl);
public record RegisterRequest(string Username, string DisplayName, string Password, string PreferredLanguage);
public record LoginRequest(string Username, string Password);
public record AuthResponse(string Token, UserDto User);
public record UpdateMeRequest(string? DisplayName, string? PreferredLanguage, string? AvatarUrl);

/// <summary>Relation: none | friend | outgoing (เราส่งคำขอไปแล้ว) | incoming (เขาส่งคำขอมา)</summary>
public record UserSearchResult(UserDto User, string Relation);

// ---------- Friends ----------
public record SendFriendRequest(string Username);
public record FriendRequestDto(int Id, UserDto From, UserDto To, string Status, DateTime CreatedAt);
public record FriendRequestsDto(List<FriendRequestDto> Incoming, List<FriendRequestDto> Outgoing);

// ---------- Conversations ----------
public record ConversationSummaryDto(
    int Id, string Type, string Title, string? AvatarUrl, int MemberCount,
    int? OtherUserId, MessageDto? LastMessage, int UnreadCount);

public record MemberDto(UserDto User, string Role, long? LastReadMessageId);
public record ConversationDetailDto(int Id, string Type, string Title, List<MemberDto> Members);
public record OpenDirectRequest(int FriendUserId);
public record CreateGroupRequest(string Name, List<int> MemberIds);
public record AddMembersRequest(List<int> UserIds);

// ---------- Messages ----------
public record MessageDto(
    long Id, int ConversationId, UserDto Sender, string Type,
    string? Content,            // null เมื่อข้อความถูก unsend
    string SourceLanguage,
    string? TranslatedText,     // คำแปลเป็นภาษาของผู้อ่าน (null ถ้าภาษาเดียวกันหรือแปลไม่ได้)
    string? TranslatedLanguage,
    DateTime SentAt, bool IsUnsent, bool CanUnsend);

public record SendMessageRequest(MessageType Type, string Content);
public record MarkReadRequest(long MessageId);
public record ReadStateDto(int UserId, long? LastReadMessageId);
public record MessageUpdatesDto(List<MessageDto> Messages, List<long> UnsentIds, List<ReadStateDto> ReadStates, DateTime ServerTime);

// ---------- Translation / Phrasebook ----------
public record TranslateRequest(string Text, string? From, string To);
public record TranslateResponse(string? TranslatedText, string Provider);
public record LanguageDto(string Code, string Name, string Flag);
public record SavePhraseRequest(long? MessageId, string OriginalText, string SourceLanguage, string TranslatedText, string TargetLanguage, string? Note);
public record PhraseDto(int Id, long? MessageId, string OriginalText, string SourceLanguage, string TranslatedText, string TargetLanguage, string? Note, DateTime CreatedAt);

public static class Mapper
{
    public static UserDto ToDto(this User u) => new(u.Id, u.Username, u.DisplayName, u.PreferredLanguage, u.AvatarUrl);
}
