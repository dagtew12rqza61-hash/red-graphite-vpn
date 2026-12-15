namespace RedGraphite.Core.Profiles;

public interface IProfileImporter
{
    ImportBatchResult ImportText(string text);
}
