using Amazon.CDK;
using Amazon.CDK.AWS.CloudFront;
using Amazon.CDK.AWS.CloudFront.Origins;
using Amazon.CDK.AWS.CloudWatch;
using Amazon.CDK.AWS.EC2;
using Amazon.CDK.AWS.ECS;
using Amazon.CDK.AWS.ECS.Patterns;
using Amazon.CDK.AWS.ElasticLoadBalancingV2;
using Amazon.CDK.AWS.Logs;
using Amazon.CDK.AWS.RDS;
using Amazon.CDK.AWS.S3;
using Constructs;
using Distribution = Amazon.CDK.AWS.CloudFront.Distribution;
using HealthCheck = Amazon.CDK.AWS.ElasticLoadBalancingV2.HealthCheck;
using Secret = Amazon.CDK.AWS.ECS.Secret;

var app = new App();
_ = new QuoteDeskStack(app, "QuoteDesk");
app.Synth();

/// <summary>Browser → CloudFront → (S3 for the page, private load balancer → Fargate for /api) → RDS and S3.</summary>
public class QuoteDeskStack : Stack
{
    public QuoteDeskStack(Construct scope, string id) : base(scope, id)
    {
        // No NAT gateway: tasks sit in public subnets but their firewall accepts only the load balancer.
        var vpc = new Vpc(this, "Vpc", new VpcProps
        {
            MaxAzs = 2,
            NatGateways = 0,
            SubnetConfiguration =
            [
                new SubnetConfiguration { Name = "public", SubnetType = SubnetType.PUBLIC, CidrMask = 24 },
                new SubnetConfiguration { Name = "data", SubnetType = SubnetType.PRIVATE_ISOLATED, CidrMask = 24 }
            ]
        });

        var database = new DatabaseInstance(this, "Database", new DatabaseInstanceProps
        {
            Engine = DatabaseInstanceEngine.Postgres(new PostgresInstanceEngineProps { Version = PostgresEngineVersion.VER_17 }),
            InstanceType = Amazon.CDK.AWS.EC2.InstanceType.Of(InstanceClass.T4G, InstanceSize.MICRO),
            Vpc = vpc,
            VpcSubnets = new SubnetSelection { SubnetType = SubnetType.PRIVATE_ISOLATED },
            DatabaseName = "quotes",
            Credentials = Credentials.FromGeneratedSecret("quotes"), // the password is created in Secrets Manager
            StorageEncrypted = true,
            BackupRetention = Duration.Days(7),
            RemovalPolicy = RemovalPolicy.SNAPSHOT
        });

        var documents = PrivateBucket("Documents");
        var site = PrivateBucket("Site");

        var logs = new LogGroup(this, "ApiLogs", new LogGroupProps { Retention = RetentionDays.ONE_MONTH, RemovalPolicy = RemovalPolicy.DESTROY });
        var api = new ApplicationLoadBalancedFargateService(this, "Api", new ApplicationLoadBalancedFargateServiceProps
        {
            Vpc = vpc,
            Cpu = 256,
            MemoryLimitMiB = 512,
            DesiredCount = 1,
            MinHealthyPercent = 100,
            AssignPublicIp = true,
            PublicLoadBalancer = false,
            OpenListener = false,
            CircuitBreaker = new DeploymentCircuitBreaker { Rollback = true }, // a version that never gets healthy is undone
            TaskSubnets = new SubnetSelection { SubnetType = SubnetType.PUBLIC },
            TaskImageOptions = new ApplicationLoadBalancedTaskImageOptions
            {
                Image = ContainerImage.FromAsset("../api"),
                ContainerPort = 8080,
                LogDriver = LogDriver.AwsLogs(new AwsLogDriverProps { LogGroup = logs, StreamPrefix = "api" }),
                Environment = new Dictionary<string, string>
                {
                    ["ConnectionStrings__Quotes"] = $"Host={database.DbInstanceEndpointAddress};Database=quotes;Username=quotes;SSL Mode=Require",
                    ["Database__MigrateOnStart"] = "true",
                    ["Documents__Bucket"] = documents.BucketName
                },
                Secrets = new Dictionary<string, Secret> { ["Database__Password"] = Secret.FromSecretsManager(database.Secret!, "password") }
            }
        });
        api.TargetGroup.ConfigureHealthCheck(new HealthCheck { Path = "/health" });
        api.LoadBalancer.Connections.AllowFrom(Peer.Ipv4(vpc.VpcCidrBlock), Port.Tcp(80), "CloudFront VPC origin");
        database.Connections.AllowDefaultPortFrom(api.Service);
        documents.GrantReadWrite(api.TaskDefinition.TaskRole, "proposals/*"); // this folder only, nothing else

        var cdn = new Distribution(this, "Cdn", new DistributionProps
        {
            DefaultRootObject = "index.html",
            DefaultBehavior = new BehaviorOptions
            {
                Origin = S3BucketOrigin.WithOriginAccessControl(site),
                ViewerProtocolPolicy = ViewerProtocolPolicy.REDIRECT_TO_HTTPS
            },
            AdditionalBehaviors = new Dictionary<string, IBehaviorOptions>
            {
                ["/api/*"] = new BehaviorOptions
                {
                    Origin = VpcOrigin_.WithApplicationLoadBalancer(api.LoadBalancer, new VpcOriginWithEndpointProps { ProtocolPolicy = OriginProtocolPolicy.HTTP_ONLY }),
                    ViewerProtocolPolicy = ViewerProtocolPolicy.HTTPS_ONLY,
                    AllowedMethods = AllowedMethods.ALLOW_ALL,
                    CachePolicy = CachePolicy.CACHING_DISABLED,
                    OriginRequestPolicy = OriginRequestPolicy.ALL_VIEWER
                }
            }
        });

        _ = new Alarm(this, "ApiErrors", new AlarmProps
        {
            AlarmDescription = "The API answered 5 or more server errors in 5 minutes.",
            Metric = api.LoadBalancer.Metrics.HttpCodeTarget(HttpCodeTarget.TARGET_5XX_COUNT, new MetricOptions { Statistic = "Sum", Period = Duration.Minutes(5) }),
            Threshold = 5,
            EvaluationPeriods = 1,
            TreatMissingData = TreatMissingData.NOT_BREACHING
        });

        _ = new CfnOutput(this, "SiteBucket", new CfnOutputProps { Value = site.BucketName });
        _ = new CfnOutput(this, "Url", new CfnOutputProps { Value = $"https://{cdn.DistributionDomainName}" });
    }

    private Bucket PrivateBucket(string id) => new(this, id, new BucketProps
    {
        BlockPublicAccess = BlockPublicAccess.BLOCK_ALL,
        Encryption = BucketEncryption.S3_MANAGED,
        EnforceSSL = true,
        RemovalPolicy = RemovalPolicy.RETAIN
    });
}
