using System.Collections.Generic;
using UnityEngine;

// Поиск пути для врагов. Карта делится на клетки 0,5 × 0,5 м. При загрузке сцены
// для каждой клетки смотрим, можно ли там стоять (нет ли стены, забора, мебели).
// Путь ищется поиском в ширину: от клетки врага во все стороны, пока не дойдём до цели.
// Двери считаются проходом: в закрытую дверь враг упрётся и начнёт её ломать (EnemyAI).
[DefaultExecutionOrder(-100)]
public class PathGrid : MonoBehaviour
{
    [Tooltip("Размер области, где враги могут ходить, м")]
    [SerializeField] Vector3 size = new Vector3(80f, 20f, 80f);

    public static PathGrid Instance;

    const float Cell = 0.5f;

    int width;
    int height;
    float left;
    float bottom;
    bool[,] free;       // true - тут можно ходить
    float[,] ground;    // высота земли или пола в клетке

    // для поиска
    int[,] cameFromX;
    int[,] cameFromZ;
    bool[,] visited;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Instance = null;

    void Awake()
    {
        Instance = this;
        width = (int)(size.x / Cell);
        height = (int)(size.z / Cell);
        left = transform.position.x - size.x / 2f;
        bottom = transform.position.z - size.z / 2f;
        free = new bool[width, height];
        ground = new float[width, height];
        cameFromX = new int[width, height];
        cameFromZ = new int[width, height];
        visited = new bool[width, height];

        float top = transform.position.y + size.y / 2f;
        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < height; z++)
            {
                Vector3 p = CellCenter(x, z);

                // самая нижняя поверхность под клеткой - это земля или пол (крыши выше)
                RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, top, p.z), Vector3.down, size.y, ~0, QueryTriggerInteraction.Ignore);
                if (hits.Length == 0)
                {
                    free[x, z] = false;
                    continue;
                }
                float lowest = hits[0].point.y;
                for (int i = 1; i < hits.Length; i++)
                {
                    if (hits[i].point.y < lowest)
                        lowest = hits[i].point.y;
                }
                ground[x, z] = lowest;

                // есть ли что-то на уровне тела
                free[x, z] = true;
                Collider[] things = Physics.OverlapBox(new Vector3(p.x, lowest + 0.9f, p.z), new Vector3(0.2f, 0.55f, 0.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < things.Length; i++)
                {
                    if (IsObstacle(things[i]))
                    {
                        free[x, z] = false;
                        break;
                    }
                }
            }
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // люди, двери и земля не мешают ходить
    static bool IsObstacle(Collider c)
    {
        if (c is TerrainCollider)
            return false;
        if (c.GetComponentInParent<Door>() != null)
            return false;
        if (c.GetComponentInParent<CharacterController>() != null)
            return false;
        if (c.GetComponentInParent<EnemyAI>() != null)
            return false;
        if (c.GetComponentInParent<Npc>() != null)
            return false;
        return true;
    }

    Vector3 CellCenter(int x, int z)
    {
        return new Vector3(left + x * Cell + Cell / 2f, 0f, bottom + z * Cell + Cell / 2f);
    }

    int CellX(Vector3 p)
    {
        return Mathf.Clamp((int)((p.x - left) / Cell), 0, width - 1);
    }

    int CellZ(Vector3 p)
    {
        return Mathf.Clamp((int)((p.z - bottom) / Cell), 0, height - 1);
    }

    // точка, куда можно пойти, рядом с p (для блуждания). Если рядом всё занято - null
    public Vector3? FreePointNear(Vector3 p)
    {
        int x = CellX(p);
        int z = CellZ(p);
        if (free[x, z])
            return new Vector3(CellCenter(x, z).x, ground[x, z], CellCenter(x, z).z);
        return null;
    }

    // Путь от from до to: список точек. null - дойти нельзя.
    // maxSteps - сколько клеток самое большее проверяем, чтобы игра не тормозила.
    public List<Vector3> FindPath(Vector3 from, Vector3 to, int maxSteps = 30000)
    {
        int startX = CellX(from);
        int startZ = CellZ(from);
        int goalX = CellX(to);
        int goalZ = CellZ(to);

        System.Array.Clear(visited, 0, visited.Length);
        Queue<int> queueX = new Queue<int>();
        Queue<int> queueZ = new Queue<int>();
        queueX.Enqueue(startX);
        queueZ.Enqueue(startZ);
        visited[startX, startZ] = true;
        cameFromX[startX, startZ] = -1;

        bool found = false;
        int endX = 0;
        int endZ = 0;
        int steps = 0;

        while (queueX.Count > 0)
        {
            int x = queueX.Dequeue();
            int z = queueZ.Dequeue();
            steps++;
            if (steps > maxSteps)
                break;

            // дошли до цели или встали вплотную к ней (цель может стоять у стены)
            if (Mathf.Abs(x - goalX) <= 1 && Mathf.Abs(z - goalZ) <= 1)
            {
                found = true;
                endX = x;
                endZ = z;
                break;
            }

            // 8 соседей: 4 прямо и 4 по диагонали
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0)
                        continue;
                    int nx = x + dx;
                    int nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= width || nz >= height)
                        continue;
                    if (visited[nx, nz])
                        continue;
                    if (free[nx, nz] == false)
                        continue;
                    // по диагонали только если не срезаем угол стены
                    if (dx != 0 && dz != 0)
                    {
                        if (free[x + dx, z] == false || free[x, z + dz] == false)
                            continue;
                    }
                    // слишком высокая ступенька - не залезть
                    if (Mathf.Abs(ground[nx, nz] - ground[x, z]) > 0.6f)
                        continue;
                    visited[nx, nz] = true;
                    cameFromX[nx, nz] = x;
                    cameFromZ[nx, nz] = z;
                    queueX.Enqueue(nx);
                    queueZ.Enqueue(nz);
                }
            }
        }

        if (found == false)
            return null;

        // идём от конца к началу по cameFrom и переворачиваем
        List<Vector3> path = new List<Vector3>();
        int cx = endX;
        int cz = endZ;
        while (cx != -1)
        {
            Vector3 c = CellCenter(cx, cz);
            path.Add(new Vector3(c.x, ground[cx, cz], c.z));
            int px = cameFromX[cx, cz];
            int pz = cameFromZ[cx, cz];
            cx = px;
            cz = pz;
        }
        path.Reverse();
        return path;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(transform.position, size);
    }
}
