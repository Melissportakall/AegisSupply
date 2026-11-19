namespace AegisSupply.Infrastructure.Messaging;

public static class MessagingTopology
{
    public const string Exchange = "aegis.events";
    public const string DisruptionQueue = "disruption.events";
    public const string DisruptionRoutingKey = "disruption.detected";
    public const string DeadLetterExchange = "aegis.dead";
    public const string DeadLetterQueue = "disruption.dead";
    public const string DeadLetterRoutingKey = "disruption.dead";
    public const int DeliveryLimit = 5;
}
