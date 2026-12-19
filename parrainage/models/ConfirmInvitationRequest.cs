namespace parrainage.models
{
    public class ConfirmInvitationRequest
    {
        public string Token { get; set; }
        public int InviteId { get; set; } // filleul après inscription
    }
}
