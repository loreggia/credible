using System.Text.Json;
using System.Text.Json.Serialization;
using Credible.Shared.Models.Account;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Connection;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Roles;
using Credible.Shared.Models.Search;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Settings;
using Credible.Shared.Models.Transforms;
using Credible.Shared.Models.Transport;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Shared.Models;

[JsonSerializable(typeof(ErrorResponse))]
[JsonSerializable(typeof(ConnectionIdentityResponse))]
[JsonSerializable(typeof(CreateTransportSessionRequest))]
[JsonSerializable(typeof(CreateTransportSessionResponse))]
[JsonSerializable(typeof(ListResponse<AuditListItem>))]
[JsonSerializable(typeof(AuditListRequest))]
[JsonSerializable(typeof(List<AuditUser>))]
[JsonSerializable(typeof(AddClientKeyRequest))]
[JsonSerializable(typeof(ClientKeyResponse))]
[JsonSerializable(typeof(ListResponse<ClientListItem>))]
[JsonSerializable(typeof(CreateClientRequest))]
[JsonSerializable(typeof(CreateClientResponse))]
[JsonSerializable(typeof(UpdateClientRequest))]
[JsonSerializable(typeof(IReadOnlyList<FederatedCredentialInfo>))]
[JsonSerializable(typeof(FederatedCredentialInfo))]
[JsonSerializable(typeof(SaveFederatedCredentialRequest))]
[JsonSerializable(typeof(FederationSettings))]
[JsonSerializable(typeof(HomeSetup))]
[JsonSerializable(typeof(IReadOnlyList<RecentChange>))]
[JsonSerializable(typeof(CreateFolderRequest))]
[JsonSerializable(typeof(CreateFolderResponse))]
[JsonSerializable(typeof(UpdateFolderRequest))]
[JsonSerializable(typeof(UpdateFolderPermissionsRequest))]
[JsonSerializable(typeof(ListResponse<PermissionListItem>))]
[JsonSerializable(typeof(ListResponse<ObjectListItem>))]
[JsonSerializable(typeof(GetSecretResponse))]
[JsonSerializable(typeof(CreateSecretRequest))]
[JsonSerializable(typeof(UpdateSecretRequest))]
[JsonSerializable(typeof(SetSecretValueRequest))]
[JsonSerializable(typeof(SetSecretValueResponse))]
[JsonSerializable(typeof(MoveSecretRequest))]
[JsonSerializable(typeof(GetSecretValueRequest))]
[JsonSerializable(typeof(GetSecretValueResponse))]
[JsonSerializable(typeof(GetSecretValuesRequest))]
[JsonSerializable(typeof(GetSecretValuesResponse))]
[JsonSerializable(typeof(ListResponse<SecretVersionListItem>))]
[JsonSerializable(typeof(ListResponse<ExpiringSecretListItem>))]
[JsonSerializable(typeof(RestoreSecretVersionResponse))]
[JsonSerializable(typeof(RevokeSecretValueRequest))]
[JsonSerializable(typeof(UnrevokeSecretValueRequest))]
[JsonSerializable(typeof(ListResponse<FolderListItem>))]
[JsonSerializable(typeof(ListResponse<FolderItem>))]
[JsonSerializable(typeof(ListResponse<SecretListItem>))]
[JsonSerializable(typeof(ListResponse<TransformListItem>))]
[JsonSerializable(typeof(ListResponse<TransformHandlerListItem>))]
[JsonSerializable(typeof(GetTransformResponse))]
[JsonSerializable(typeof(GetTransformResponse.TransformStep), TypeInfoPropertyName = "GetTransformResponseStep")]
[JsonSerializable(
    typeof(IEnumerable<GetTransformResponse.TransformStep>),
    TypeInfoPropertyName = "GetTransformResponseSteps"
)]
[JsonSerializable(typeof(CreateTransformRequest))]
[JsonSerializable(typeof(CreateTransformRequest.TransformStep), TypeInfoPropertyName = "CreateTransformRequestStep")]
[JsonSerializable(
    typeof(IEnumerable<CreateTransformRequest.TransformStep>),
    TypeInfoPropertyName = "CreateTransformRequestSteps"
)]
[JsonSerializable(typeof(UpdateTransformRequest))]
[JsonSerializable(typeof(UpdateTransformRequest.TransformStep), TypeInfoPropertyName = "UpdateTransformRequestStep")]
[JsonSerializable(
    typeof(IEnumerable<UpdateTransformRequest.TransformStep>),
    TypeInfoPropertyName = "UpdateTransformRequestSteps"
)]
[JsonSerializable(typeof(ExecuteTransformPreviewRequest))]
[JsonSerializable(typeof(ExecuteTransformRequest))]
[JsonSerializable(typeof(ExecuteTransformResponse))]
[JsonSerializable(typeof(CreateUserGroupRequest))]
[JsonSerializable(typeof(UpdateUserGroupRequest))]
[JsonSerializable(typeof(ListResponse<UserListItem>))]
[JsonSerializable(typeof(UserGroupDetailResponse))]
[JsonSerializable(typeof(CreateUserRequest))]
[JsonSerializable(typeof(CreateUserResponse))]
[JsonSerializable(typeof(ResetUserPasswordResponse))]
[JsonSerializable(typeof(UpdateUserRequest))]
[JsonSerializable(typeof(ListResponse<UserGroupListItem>))]
[JsonSerializable(typeof(UserDetailResponse))]
[JsonSerializable(typeof(AccountPermissionsResponse))]
[JsonSerializable(typeof(SetAccountLanguageRequest))]
[JsonSerializable(typeof(ListResponse<EnvironmentListItem>))]
[JsonSerializable(typeof(CreateEnvironmentRequest))]
[JsonSerializable(typeof(CreateEnvironmentResponse))]
[JsonSerializable(typeof(UpdateEnvironmentRequest))]
[JsonSerializable(typeof(MoveEnvironmentRequest))]
[JsonSerializable(typeof(ListResponse<RoleListItem>))]
[JsonSerializable(typeof(RoleDetailResponse))]
[JsonSerializable(typeof(CreateRoleRequest))]
[JsonSerializable(typeof(CreateRoleResponse))]
[JsonSerializable(typeof(UpdateRoleRequest))]
[JsonSerializable(typeof(SearchResponse))]
[JsonSerializable(typeof(ServerSettingsResponse))]
[JsonSerializable(typeof(RuntimeSettingsResponse))]
[JsonSerializable(typeof(UpdateRuntimeSettingsRequest))]
// the same defaults as ASP.NET Core (camelCase, case-insensitive), so Default matches the API's JSON
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
public partial class GeneratedJsonContext : JsonSerializerContext;
