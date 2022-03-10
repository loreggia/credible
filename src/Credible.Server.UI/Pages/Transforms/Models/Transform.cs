namespace Credible.Server.UI.Pages.Transforms.Models
{
    public class Transform
    {
        public Transform(Guid uid, string name, IEnumerable<TransformStep>? steps = null)
        {
            Uid = uid;
            Name = name;

            if (steps != null)
            {
                Steps.AddRange(steps);
            }
        }

        public string Name { get; set; }
        public List<TransformStep> Steps { get; } = new();
        public Guid Uid { get; set; }
    }
}
