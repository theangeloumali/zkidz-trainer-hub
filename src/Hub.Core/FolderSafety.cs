using System.Security.AccessControl;
using System.Security.Principal;

namespace Hub.Core;

public static class FolderSafety
{
    static readonly SecurityIdentifier[] Trusted =
    [
        new(WellKnownSidType.BuiltinAdministratorsSid, null),
        new(WellKnownSidType.LocalSystemSid, null),
        new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464"), // TrustedInstaller
        new(WellKnownSidType.CreatorOwnerSid, null),
    ];

    /// <summary>Rights that let someone rename or re-permission a folder on the way to the hub.</summary>
    public const FileSystemRights AncestorRights = FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    public const FileSystemRights TargetRights = AncestorRights | FileSystemRights.WriteData | FileSystemRights.AppendData;

    /// <summary>
    /// Anyone who can change this folder could run code as administrator at the next elevated start.
    /// Its owner can always grant itself access, and a parent that lets others rename it lets them swap the folder.
    /// </summary>
    public static bool IsWritableByNonAdmins(string folder)
    {
        var rights = TargetRights;
        bool isTarget = true;
        for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent, rights = AncestorRights, isTarget = false)
        {
            var security = current.GetAccessControl();
            if (security.GetOwner(typeof(SecurityIdentifier)) is SecurityIdentifier owner && !Trusted.Contains(owner)) return true;
            if (GrantsNonAdmins(security, current.Parent is null ? rights & ~FileSystemRights.Delete : rights, isTarget)) return true; // a drive root can't be renamed
        }
        return false;
    }

    /// <summary>An inherit-only rule still counts on the hub's own folder when it reaches the exe and DLLs inside.</summary>
    public static bool GrantsNonAdmins(DirectorySecurity security, FileSystemRights rights, bool isTarget) =>
        security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Any(rule =>
            rule.AccessControlType == AccessControlType.Allow
            && ((rule.PropagationFlags & PropagationFlags.InheritOnly) == 0 || (isTarget && (rule.InheritanceFlags & InheritanceFlags.ObjectInherit) != 0))
            && (rule.FileSystemRights & rights) != 0
            && !Trusted.Contains((SecurityIdentifier)rule.IdentityReference));
}
