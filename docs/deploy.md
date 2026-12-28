# Deploying to AWS

This has not been run against a real account. It creates billed resources: the load balancer, the database and the Fargate task cost money every hour, even with no visitors. Check the [AWS pricing calculator](https://calculator.aws) and set a budget alert first. Read the sign-in limit in the README too.

```bash
cd infra
npx aws-cdk@2 bootstrap     # once per account and region
npx aws-cdk@2 diff          # read what will be created
npx aws-cdk@2 deploy        # prints SiteBucket and Url

cd ../web && npm ci && npm run build
aws s3 sync dist s3://<SiteBucket> --delete
```

After a new page version, also run `aws cloudfront create-invalidation --distribution-id <id> --paths /index.html`.

**If a version is bad:** a release that never becomes healthy is rolled back by ECS. For any other problem, deploy the previous commit.

**Where to look:** API logs are JSON in the `ApiLogs` group in CloudWatch. The `ApiErrors` alarm changes state after 5 server errors in 5 minutes; add an SNS action to receive it by email.

**Removing it:** `npx aws-cdk@2 destroy` keeps both buckets and a final database snapshot, so no data is lost by accident. Delete those by hand to stop all charges.
