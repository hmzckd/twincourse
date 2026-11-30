using JasperFx;
using Microsoft.Extensions.Configuration;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Postgresql;
using Wolverine.RabbitMQ;

namespace TwinCourse.Messaging;

public static class MessagingSetup
{
    public const string CatalogQueue = "catalog";
    public const string WalletQueue = "wallet";
    public const string EnrollmentQueue = "enrollment";
    public const string NotificationQueue = "notification";

    private const string CourseCreatedExchange = "course-created";
    private const string CouponCreatedExchange = "coupon-created";
    private const string EnrollmentConfirmedExchange = "enrollment-confirmed";

    public static void UseTwinCourseMessaging(this WolverineOptions options, IConfiguration configuration, string service)
    {
        options.ServiceName = service;

        options.PersistMessagesWithPostgresql(configuration.GetConnectionString($"{service}-db")!, "wolverine");
        options.AutoBuildMessageStorageOnStartup = AutoCreate.CreateOrUpdate;
        options.UseEntityFrameworkCoreTransactions();
        options.Policies.AutoApplyTransactions();
        options.Policies.UseDurableInboxOnAllListeners();
        options.Policies.UseDurableOutboxOnAllSendingEndpoints();

        options.Policies.OnAnyException()
            .RetryWithCooldown(TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500))
            .Then.MoveToErrorQueue();

        options.UseRabbitMqUsingNamedConnection("rabbitmq")
            .AutoProvision()
            .DeclareExchange(CourseCreatedExchange, exchange => exchange.BindQueue(EnrollmentQueue))
            .DeclareExchange(CouponCreatedExchange, exchange => exchange.BindQueue(EnrollmentQueue))
            .DeclareExchange(EnrollmentConfirmedExchange, exchange => exchange.BindQueue(NotificationQueue));

        options.ListenToRabbitQueue(service);

        options.PublishMessage<CourseCreated>().ToRabbitExchange(CourseCreatedExchange);
        options.PublishMessage<CouponCreated>().ToRabbitExchange(CouponCreatedExchange);
        options.PublishMessage<EnrollmentConfirmed>().ToRabbitExchange(EnrollmentConfirmedExchange);

        options.PublishMessage<ReserveSeat>().ToRabbitQueue(CatalogQueue);
        options.PublishMessage<ReleaseSeat>().ToRabbitQueue(CatalogQueue);
        options.PublishMessage<DebitCredits>().ToRabbitQueue(WalletQueue);

        options.PublishMessage<SeatReserved>().ToRabbitQueue(EnrollmentQueue);
        options.PublishMessage<SeatRejected>().ToRabbitQueue(EnrollmentQueue);
        options.PublishMessage<CreditsDebited>().ToRabbitQueue(EnrollmentQueue);
        options.PublishMessage<DebitRejected>().ToRabbitQueue(EnrollmentQueue);
    }
}
