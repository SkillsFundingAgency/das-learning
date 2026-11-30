Feature: Approval Created

Scenario: Create Apprenticeship from approved commitment
	Given An apprenticeship has been created as part of the approvals journey
	Then an Apprenticeship record is created
	And an ApprovedLearningCreatedEvent event is published

Scenario: A repeated approval republishes the event without creating a duplicate
	Given An apprenticeship has been created as part of the approvals journey
	When the same approval is received again
	Then an Apprenticeship record is created
	And the apprenticeship is not duplicated
	And the ApprovedLearningCreatedEvent event is published again with the same keys