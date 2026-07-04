# Weekend Project: Azure-Native Case Automation System
### Cosmos DB + Logic Apps + C# + Microsoft Foundry — no Power Platform/Dataverse required

**Why this version:** Everything here runs inside Azure, where your student account already works reliably. No environment provisioning, no security roles, no tenant propagation delays — the exact class of problems that ate your weekend last time.

**Bonus:** this stack maps even more directly onto the Caterpillar JD than the Dataverse version did — it explicitly calls out **"Azure Logic Apps, Service Bus, Data Factory"** as integration tools, and this project uses Logic Apps as its automation core.

**What you're building:**
A support-case system where:
1. Cases live in **Azure Cosmos DB** (a NoSQL database — think "cases as JSON documents")
2. An **Azure Logic App** watches for new/changed cases and auto-escalates based on priority (email + status update)
3. A **C# console app** talks to Cosmos DB directly via the official SDK to create/read/update cases
4. (Stretch) A **Microsoft Foundry agent** reasons about incoming cases, decides priority, and calls a tool to update Cosmos DB — the agentic AI layer

---

## Before You Start: Accounts & Tools

You already have everything you need — no new signups.

| Tool | Where | Notes |
|---|---|---|
| Azure for Students | https://portal.azure.com | Your existing $100 credit covers this whole project many times over — Cosmos DB and Logic Apps both have generous free tiers. |
| Visual Studio Code or Enterprise | Already installed | For the C# console app. |
| Microsoft Foundry | https://ai.azure.com | Already set up from before. |

That's it. No Power Apps, no Dataverse, no separate tenant juggling.

---

## Saturday Morning: Cosmos DB Setup (1.5–2 hrs)

### Step 1: Create a Cosmos DB account
1. Go to https://portal.azure.com → **Create a resource** → search **Azure Cosmos DB** → **Create**
2. Choose API: **Azure Cosmos DB for NoSQL** (the default, most common option)
3. Fill in:
   - Subscription: your student subscription
   - Resource group: create new, e.g. `case-automation-rg`
   - Account name: something globally unique, e.g. `yourname-caseautomation`
   - Location: closest region to you
   - Capacity mode: **Serverless** (cheapest for a weekend project — pay only for what you use, no need to provision throughput)
4. Click **Review + create** → **Create** (takes 5–10 minutes to deploy)

### Step 2: Create the database and container
1. Once deployed, go to the resource → **Data Explorer** (left nav)
2. **New Container**
3. Database id: `CaseDB` (create new)
4. Container id: `Cases`
5. Partition key: `/priority` (a reasonable field to partition on for this size of data)
6. Click **OK**

### Step 3: Add sample data
In Data Explorer → your `Cases` container → **New Item**, paste in documents like this one at a time (or use the **Items** view's bulk options if available):

```json
{
  "id": "case-001",
  "title": "Unable to log into portal",
  "description": "Customer gets 'invalid credentials' error despite correct password. Password reset link also not arriving.",
  "priority": "Medium",
  "status": "New",
  "customerEmail": "j.rivera@acmecorp.com"
}
```

Add 5-6 of these with varying priority/status (reuse the sample data from earlier — Medium/New, Critical/New, Low/New, Low/In Progress, High/In Progress, Medium/Resolved). Make sure at least one is `"priority": "Critical"` or `"High"` — you'll need it to test the Logic App escalation.

**Checkpoint:** you should see 5-6 items listed in Data Explorer, and be able to open/edit one manually.

### Step 4: Note your connection details
Go to **Settings → Keys** (left nav) and copy:
- **URI**
- **Primary Key**

You'll need both for the C# app (Step 7) and can reuse them for the Logic App connection.

---

## Saturday Afternoon: Logic App for Auto-Escalation (2–3 hrs)

### Step 5: Create the Logic App
1. Go to https://portal.azure.com → **Create a resource** → search **Logic App** → **Create**
2. Choose **Consumption** plan type (simplest, pay-per-execution — fine for testing)
3. Same resource group as before, pick a name like `case-escalation-flow`, same region
4. Create → wait for deployment → **Go to resource**

### Step 6: Design the workflow

**Important:** the Cosmos DB connector on the Consumption plan has no push-based trigger — only **Recurrence** (timer) and **HTTP request** are available. So this flow polls for new cases every few minutes rather than reacting instantly. That's a normal, common pattern — worth mentioning as-is if it comes up in an interview.

1. Click **Logic app designer**
2. Trigger: search and select **Recurrence** → set **Interval: 3**, **Frequency: Minute** (fine for a demo)
3. Add an action: search **Azure Cosmos DB** → **Query documents V5**
   - Configure the connection using the URI/Key from Step 4
   - Database: `CaseDB`, Container: `Cases`
   - Query:
     ```sql
     SELECT * FROM c WHERE c.status = 'New' AND (c.priority = 'High' OR c.priority = 'Critical')
     ```
4. Add a **For each** control, set it to loop over the query results from Step 3
5. Inside the loop, add a **Gmail** action → **Send email** → send to yourself, subject "Escalation: New High Priority Case", body includes the case's title/description (pull these from the loop item's dynamic content)
6. Still inside the loop, add **Azure Cosmos DB → Create or update document (V3)** → set that item's `status` field to `"Escalated"`
   - **This step matters**: without it, the same case gets emailed again on every 3-minute poll since it still matches the query
7. **Save** the Logic App

### Step 7: Test it
- Go back to Cosmos DB Data Explorer → add a new item with `"priority": "Critical"` and `"status": "New"`
- Wait up to 3 minutes for the next scheduled run (or in the Logic App → **Overview → Run history**, use **Run Trigger → Run** to fire it immediately instead of waiting)
- Check your Gmail for the notification, and confirm the item's `status` changed to `"Escalated"` in Data Explorer

**Checkpoint:** creating a High/Critical case with status "New" in Cosmos DB should, within a few minutes (or on manual trigger), produce a visible Logic App run, an email, and an updated status.

---

## Sunday Morning: C# + Cosmos DB SDK Integration (2–3 hrs)

This is simpler than the Dataverse Web API version — no OAuth flow needed, just the SDK and your connection string.

### Step 8: Create the console app
```bash
dotnet new console -n CaseManager
cd CaseManager
dotnet add package Microsoft.Azure.Cosmos
```

### Step 9: Write the core logic
In `Program.cs`, using the URI and Key from Step 4:

```csharp
using Microsoft.Azure.Cosmos;

string endpointUri = "<your-URI>";
string primaryKey = "<your-primary-key>";

CosmosClient client = new CosmosClient(endpointUri, primaryKey);
Container container = client.GetContainer("CaseDB", "Cases");

// Example: query all open cases
var query = container.GetItemQueryIterator<dynamic>(
    "SELECT * FROM c WHERE c.status != 'Resolved'");
while (query.HasMoreResults)
{
    var response = await query.ReadNextAsync();
    foreach (var item in response)
        Console.WriteLine($"{item.id}: {item.title} ({item.priority})");
}
```

**Three things to implement** (your core demo):
- **Read**: query and print open cases (shown above)
- **Create**: `container.CreateItemAsync(newCaseObject, new PartitionKey(priority))`
- **Update**: `container.UpsertItemAsync(updatedCaseObject, new PartitionKey(priority))`

**Checkpoint:** running the console app should print your existing cases, and creating a new one from the console should immediately appear in Cosmos DB's Data Explorer.

---

## Sunday Afternoon: Foundry Agentic Triage (Stretch Goal, 2–3 hrs)

### Step 10: Build the agent
1. Go to https://ai.azure.com → your existing Foundry project → **Agents** → **New agent**
2. Deploy `gpt-4o-mini` if you haven't already
3. Instructions: *"You are a support case triage assistant. Given a case description, decide a priority (Low/Medium/High/Critical), call the `update_case` tool to set the priority and status, then draft a short, professional customer-facing acknowledgment reply."*
4. Define the tool:
   ```json
   {
     "name": "update_case",
     "description": "Updates a support case's priority and status in Cosmos DB",
     "parameters": {
       "case_id": "string",
       "priority": "string",
       "status": "string"
     }
   }
   ```
5. When the agent "calls" this tool, your C# code intercepts the call and runs the `UpsertItemAsync` update from Step 9 — the model decides *what* to call, your code does the *calling*.

### Step 11: Wire it into your console app
- Add the Foundry Agent SDK to your `CaseManager` project (or a small companion script)
- Flow: new case description → send to Foundry agent → agent responds with a tool call → your code executes the Cosmos DB update → agent produces the draft reply → print both

### Step 12: Test end-to-end
- Feed it an urgent-sounding description ("Production line down, need immediate help") → confirm it reasons to "Critical" and calls the tool correctly
- Try a mild one → confirm it doesn't over-escalate

If time runs out, it's fine to leave this partially wired — showing the reasoning work in the Foundry portal playground is still a legitimate thing to demo.

---

## Sunday Evening: Wrap-Up

### Step 13: Write your README
Cover:
- What the project does (2-3 sentences)
- Architecture: Cosmos DB → Logic App → C# app → optional Foundry agent
- What you learned / what you'd add with more time (be honest that you started with Dataverse and pivoted — this is a legitimate engineering decision, not a failure)
- Screenshots of the Logic App run history and console output

### Step 14: Push to GitHub
```bash
git init
git add .
git commit -m "Azure-native case automation: Cosmos DB + Logic Apps + C# SDK + Foundry agent"
git remote add origin <your-repo-url>
git push -u origin main
```

---

## What You'll Be Able to Say in an Interview

> "I built a support-case automation system using Cosmos DB as the data layer, an Azure Logic App for priority-based escalation, a C# console app integrating directly via the Cosmos DB SDK, and a Microsoft Foundry agent that reasons about incoming cases and takes action through a tool call — deciding priority and updating the record, not just following a fixed script."

That covers: Azure data services, Logic Apps (explicitly named in the JD), C#, real integration work, and hands-on agentic AI — a strong overlap with the "Integration Engineering" and "Automation & AI Solutions" sections of the JD, even without touching Dataverse directly.

---

## If You Get Stuck

- **Logic App not picking up new cases:** remember this runs on a 3-minute timer, not instantly — use **Run Trigger → Run** in the Overview page to force an immediate run while testing instead of waiting.
- **Same case getting emailed repeatedly:** means the "update status to Escalated" step isn't running or isn't saving — check the run history's action-level details to see what value was actually sent.
- **Gmail connector asking for OAuth consent repeatedly:** normal for personal Gmail connections in Logic Apps; just re-authenticate, it's a one-time thing once it sticks.
- **C# SDK connection errors:** double check you copied the **Primary Key**, not the connection string with extra parameters — the SDK constructor here wants URI and key separately.
- **Running low on time:** cut the Foundry stretch goal first; a working Cosmos DB + Logic App + C# core already tells a complete story.

Good luck — this version should be much smoother than the Dataverse route. If anything doesn't match what you're seeing on screen, send a screenshot and we'll sort it out.
