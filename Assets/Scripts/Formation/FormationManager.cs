
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class FormationManager : MonoBehaviour
{
    [SerializeField] private float formationSpacing = 2.5f;
    [SerializeField] private float navMeshSearchRadius = 2f;

    public Dictionary<UnitSelection, Vector3> CalculateFormation(
        List<UnitSelection> selectedUnits,
        Vector3 center)
    {
        Dictionary<UnitSelection, Vector3> assignments =
            new Dictionary<UnitSelection, Vector3>();

        List<UnitSelection> units = new List<UnitSelection>();

        foreach (UnitSelection unit in selectedUnits)
        {
            if (unit != null &&
                unit.GetComponent<UnitMovement>() != null)
            {
                units.Add(unit);
            }
        }

        int count = units.Count;

        if (count == 0)
            return assignments;

        if (count == 1)
        {
            assignments.Add(units[0], center);
            return assignments;
        }

        Vector3 averagePosition = Vector3.zero;

        foreach (UnitSelection unit in units)
            averagePosition += unit.transform.position;

        averagePosition /= count;

        Vector3 forward = center - averagePosition;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;

        forward.Normalize();

        Vector3 right =
            Vector3.Cross(Vector3.up, forward).normalized;

        int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
        int rows = Mathf.CeilToInt((float)count / columns);

        List<Vector3> availablePositions =
            new List<Vector3>();

        for (int row = 0; row < rows; row++)
        {
            int unitsInRow = Mathf.Min(
                columns,
                count - row * columns
            );

            for (int col = 0; col < unitsInRow; col++)
            {
                float xOffset =
                    (col - (unitsInRow - 1) / 2f)
                    * formationSpacing;

                float zOffset =
                    (row - (rows - 1) / 2f)
                    * formationSpacing;

                Vector3 desiredPosition =
                    center +
                    right * xOffset +
                    forward * zOffset;

                if (NavMesh.SamplePosition(
                    desiredPosition,
                    out NavMeshHit navHit,
                    navMeshSearchRadius,
                    NavMesh.AllAreas))
                {
                    availablePositions.Add(navHit.position);
                }
                else
                {
                    availablePositions.Add(desiredPosition);
                }
            }
        }

        while (units.Count > 0 &&
               availablePositions.Count > 0)
        {
            float bestDistance = float.MaxValue;
            int bestUnitIndex = -1;
            int bestPositionIndex = -1;

            for (int i = 0; i < units.Count; i++)
            {
                for (int j = 0; j < availablePositions.Count; j++)
                {
                    float distance = Vector3.SqrMagnitude(
                        units[i].transform.position -
                        availablePositions[j]
                    );

                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestUnitIndex = i;
                        bestPositionIndex = j;
                    }
                }
            }

            assignments.Add(
                units[bestUnitIndex],
                availablePositions[bestPositionIndex]
            );

            units.RemoveAt(bestUnitIndex);
            availablePositions.RemoveAt(bestPositionIndex);
        }

        return assignments;
    }
}
